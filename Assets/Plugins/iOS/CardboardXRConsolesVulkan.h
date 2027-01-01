// Lets an emulator draw with the phone's graphics chip, for CardboardXRConsoles.cpp, which is the only file that includes this. The 3DS's needs it: it
// speaks Vulkan, which iPhones only have through MoltenVK, a framework that's put in the app with the emulators (Native/Consoles/build.py).
//   Each finished picture is copied to memory that Unity reads. The emulator hands its drawing to a thread of its own and says that a picture is
// finished before that thread has sent it to the chip, so a copy made then would often be of the picture before, which shows as judder. So its calls to
// Vulkan are looked at on their way, and the copy goes right behind the drawing it's of (OnSubmit).
#pragma once

namespace Gpu
{
#define GPU_INSTANCE(X) X(EnumeratePhysicalDevices) X(GetPhysicalDeviceMemoryProperties) X(GetDeviceProcAddr) X(DestroyInstance)
#define GPU_DEVICE(X) X(CreateCommandPool) X(DestroyCommandPool) X(AllocateCommandBuffers) X(BeginCommandBuffer) X(EndCommandBuffer) \
    X(CmdPipelineBarrier) X(CmdCopyImageToBuffer) X(CmdBeginRenderPass) X(QueueSubmit) X(CreateFence) X(DestroyFence) X(ResetFences) X(GetFenceStatus) \
    X(CreateBuffer) X(DestroyBuffer) X(GetBufferMemoryRequirements) X(AllocateMemory) X(FreeMemory) X(BindBufferMemory) X(MapMemory) \
    X(CreateFramebuffer) X(DestroyFramebuffer) X(DeviceWaitIdle) X(DestroyDevice) \
    X(CreateGraphicsPipelines) X(DestroyPipeline) X(CmdBindPipeline) X(CmdDraw) X(CmdDrawIndexed) X(DestroyShaderModule) X(DestroyPipelineLayout) \
    X(DestroyRenderPass) X(CreatePipelineCache) X(DestroyPipelineCache) X(GetPipelineCacheData)
#define GPU_FIELD(name) PFN_vk##name name;
    struct Calls
    {
        PFN_vkGetInstanceProcAddr GetInstanceProcAddr;
        GPU_INSTANCE(GPU_FIELD)
        GPU_DEVICE(GPU_FIELD)
    };
#undef GPU_FIELD

    // One copy of a picture. Three, so that one can be shown and one be under way while the next is started.
    struct Copy
    {
        VkCommandBuffer commands;
        VkFence fence;
        VkBuffer buffer;
        VkDeviceMemory memory;
        void* pixels;
        VkDeviceSize size;
        unsigned width, height;
        // Not finished by the chip yet, as far as is known.
        bool isUnderWay;
        // Being read by Unity.
        bool isTaken;
        // Counts up, so the newest is known. 0 before its first and once it's been shown.
        uint64_t turn;
    };

    // What a picture is drawn into.
    struct Target
    {
        VkImageView view;
        unsigned width, height;
    };

    const int k_Copies = 3;
    // Without a copy behind the drawing for this many pictures, they're copied as they're announced.
    const int k_Missed = 4;

    Calls s_Vk;
    VkInstance s_Instance;
    VkCommandPool s_Pool;
    retro_vulkan_context s_Device;
    retro_hw_render_interface_vulkan s_Interface;
    std::atomic<bool> s_IsOn{false};
    // For how long the game has waited for the chip, in seconds, all in all.
    std::atomic<double> s_Waited{0};

    // One at a time to the chip.
    pthread_mutex_t s_QueueLock = PTHREAD_MUTEX_INITIALIZER;
    // Guards what follows. Taken after s_QueueLock where both are.
    pthread_mutex_t s_CopyLock = PTHREAD_MUTEX_INITIALIZER;
    pthread_cond_t s_Taken = PTHREAD_COND_INITIALIZER;
    Copy s_Copies[k_Copies];
    uint64_t s_Turn;
    std::map<VkFramebuffer, Target> s_Targets;
    // The picture that's announced, and the commands that draw the next one.
    VkImage s_Image;
    VkImageView s_View;
    VkCommandBuffer s_Drawing;
    Target s_DrawnTo;
    int s_SinceCopy;

    struct Locked
    {
        pthread_mutex_t* lock;
        explicit Locked(pthread_mutex_t* which) : lock(which) { pthread_mutex_lock(lock); }
        ~Locked() { pthread_mutex_unlock(lock); }
    };

#include "CardboardXRConsolesBuilds.h"

    // ---- Copying ----

    // With s_CopyLock held.
    void LookWhatIsDone()
    {
        for (Copy& copy : s_Copies)
        {
            if (!copy.isUnderWay)
                continue;
            VkResult state = s_Vk.GetFenceStatus(s_Device.device, copy.fence);
            if (state == VK_NOT_READY)
                continue;
            copy.isUnderWay = false;
            if (state != VK_SUCCESS)
                copy.turn = 0;
        }
    }

    void FreeBuffer(Copy& copy)
    {
        if (copy.buffer != VK_NULL_HANDLE)
            s_Vk.DestroyBuffer(s_Device.device, copy.buffer, NULL);
        if (copy.memory != VK_NULL_HANDLE)
            s_Vk.FreeMemory(s_Device.device, copy.memory, NULL);
        copy.buffer = VK_NULL_HANDLE;
        copy.memory = VK_NULL_HANDLE;
        copy.pixels = NULL;
        copy.size = 0;
    }

    bool MakeRoom(Copy& copy, VkDeviceSize size)
    {
        if (copy.size == size)
            return true;
        FreeBuffer(copy);
        VkBufferCreateInfo about = { VK_STRUCTURE_TYPE_BUFFER_CREATE_INFO };
        about.size = size;
        about.usage = VK_BUFFER_USAGE_TRANSFER_DST_BIT;
        about.sharingMode = VK_SHARING_MODE_EXCLUSIVE;
        if (s_Vk.CreateBuffer(s_Device.device, &about, NULL, &copy.buffer) != VK_SUCCESS)
            return false;
        VkMemoryRequirements needs;
        s_Vk.GetBufferMemoryRequirements(s_Device.device, copy.buffer, &needs);
        VkPhysicalDeviceMemoryProperties kinds;
        s_Vk.GetPhysicalDeviceMemoryProperties(s_Device.gpu, &kinds);
        // Memory that's quick to read from here if there is any.
        const VkMemoryPropertyFlags must = VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT | VK_MEMORY_PROPERTY_HOST_COHERENT_BIT;
        int kind = -1;
        for (VkMemoryPropertyFlags wanted : { (VkMemoryPropertyFlags)(must | VK_MEMORY_PROPERTY_HOST_CACHED_BIT), must })
        {
            for (uint32_t i = 0; i < kinds.memoryTypeCount && kind < 0; i++)
            {
                if ((needs.memoryTypeBits >> i & 1) != 0 && (kinds.memoryTypes[i].propertyFlags & wanted) == wanted)
                    kind = (int)i;
            }
        }
        VkMemoryAllocateInfo room = { VK_STRUCTURE_TYPE_MEMORY_ALLOCATE_INFO };
        room.allocationSize = needs.size;
        room.memoryTypeIndex = (uint32_t)kind;
        if (kind < 0 || s_Vk.AllocateMemory(s_Device.device, &room, NULL, &copy.memory) != VK_SUCCESS ||
            s_Vk.BindBufferMemory(s_Device.device, copy.buffer, copy.memory, 0) != VK_SUCCESS ||
            s_Vk.MapMemory(s_Device.device, copy.memory, 0, VK_WHOLE_SIZE, 0, &copy.pixels) != VK_SUCCESS)
        {
            FreeBuffer(copy);
            return false;
        }
        copy.size = size;
        return true;
    }

    // Sends off a copy of the picture as the chip's work so far leaves it. With both locks held.
    void CopyPicture(unsigned width, unsigned height)
    {
        LookWhatIsDone();
        // The one that has been there the longest. The newest finished one is only written over if it has been shown.
        Copy* copy = NULL;
        for (Copy& each : s_Copies)
        {
            if (!each.isUnderWay && !each.isTaken && (copy == NULL || each.turn < copy->turn))
                copy = &each;
        }
        if (copy == NULL || width == 0 || height == 0 || s_Image == VK_NULL_HANDLE)
            return;
        copy->turn = 0;
        if (!MakeRoom(*copy, (VkDeviceSize)width * height * 4))
            return;
        VkCommandBufferBeginInfo begin = { VK_STRUCTURE_TYPE_COMMAND_BUFFER_BEGIN_INFO };
        begin.flags = VK_COMMAND_BUFFER_USAGE_ONE_TIME_SUBMIT_BIT;
        if (s_Vk.BeginCommandBuffer(copy->commands, &begin) != VK_SUCCESS)
            return;
        VkImageMemoryBarrier image = { VK_STRUCTURE_TYPE_IMAGE_MEMORY_BARRIER };
        image.srcAccessMask = VK_ACCESS_COLOR_ATTACHMENT_WRITE_BIT;
        image.dstAccessMask = VK_ACCESS_TRANSFER_READ_BIT;
        image.oldLayout = VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;
        image.newLayout = VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL;
        image.srcQueueFamilyIndex = image.dstQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED;
        image.image = s_Image;
        image.subresourceRange = { VK_IMAGE_ASPECT_COLOR_BIT, 0, 1, 0, 1 };
        s_Vk.CmdPipelineBarrier(copy->commands, VK_PIPELINE_STAGE_COLOR_ATTACHMENT_OUTPUT_BIT, VK_PIPELINE_STAGE_TRANSFER_BIT, 0, 0, NULL, 0, NULL, 1, &image);
        VkBufferImageCopy region = {};
        region.imageSubresource = { VK_IMAGE_ASPECT_COLOR_BIT, 0, 0, 1 };
        region.imageExtent = { width, height, 1 };
        s_Vk.CmdCopyImageToBuffer(copy->commands, s_Image, VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL, copy->buffer, 1, &region);
        // As the emulator left it, and the copy ready to be read here.
        image.srcAccessMask = VK_ACCESS_TRANSFER_READ_BIT;
        image.dstAccessMask = VK_ACCESS_COLOR_ATTACHMENT_WRITE_BIT;
        image.oldLayout = VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL;
        image.newLayout = VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;
        VkBufferMemoryBarrier read = { VK_STRUCTURE_TYPE_BUFFER_MEMORY_BARRIER };
        read.srcAccessMask = VK_ACCESS_TRANSFER_WRITE_BIT;
        read.dstAccessMask = VK_ACCESS_HOST_READ_BIT;
        read.srcQueueFamilyIndex = read.dstQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED;
        read.buffer = copy->buffer;
        read.size = VK_WHOLE_SIZE;
        s_Vk.CmdPipelineBarrier(copy->commands, VK_PIPELINE_STAGE_TRANSFER_BIT, VK_PIPELINE_STAGE_COLOR_ATTACHMENT_OUTPUT_BIT | VK_PIPELINE_STAGE_HOST_BIT, 0,
            0, NULL, 1, &read, 1, &image);
        VkSubmitInfo work = { VK_STRUCTURE_TYPE_SUBMIT_INFO };
        work.commandBufferCount = 1;
        work.pCommandBuffers = &copy->commands;
        if (s_Vk.EndCommandBuffer(copy->commands) != VK_SUCCESS || s_Vk.ResetFences(s_Device.device, 1, &copy->fence) != VK_SUCCESS ||
            s_Vk.QueueSubmit(s_Device.queue, 1, &work, copy->fence) != VK_SUCCESS)
            return;
        copy->width = width;
        copy->height = height;
        copy->turn = ++s_Turn;
        copy->isUnderWay = true;
    }

    // The newest finished picture, upside down as Unity has them, if it hasn't been taken yet and it's of the size there's room for. size is then its size.
    // The game goes on meanwhile: it has two others to copy to.
    bool Take(uint8_t* pixels, int* size)
    {
        Copy* newest = NULL;
        {
            Locked locked(&s_CopyLock);
            if (!s_IsOn)
                return false;
            LookWhatIsDone();
            for (Copy& each : s_Copies)
            {
                if (!each.isUnderWay && each.turn > 0 && (newest == NULL || each.turn > newest->turn))
                    newest = &each;
            }
            if (newest == NULL)
                return false;
            bool fits = pixels != NULL && size[0] == (int)newest->width && size[1] == (int)newest->height;
            size[0] = (int)newest->width;
            size[1] = (int)newest->height;
            if (!fits)
                return false;
            newest->isTaken = true;
        }
        const size_t row = newest->width;
        for (unsigned y = 0; y < newest->height; y++)
        {
            const uint32_t* from = (const uint32_t*)newest->pixels + y * row;
            uint32_t* to = (uint32_t*)pixels + (newest->height - 1 - y) * row;
            // Never see-through, whatever the game left there.
            for (size_t x = 0; x < row; x++)
                to[x] = from[x] | 0xFF000000u;
        }
        Locked locked(&s_CopyLock);
        newest->isTaken = false;
        pthread_cond_broadcast(&s_Taken);
        // It and any older ones have had their time.
        uint64_t shown = newest->turn;
        for (Copy& each : s_Copies)
        {
            if (!each.isUnderWay && each.turn <= shown)
                each.turn = 0;
        }
        return true;
    }

    // ---- What the emulator calls, on its way to Vulkan ----

    VKAPI_ATTR VkResult VKAPI_CALL OnCreateFramebuffer(VkDevice device, const VkFramebufferCreateInfo* about, const VkAllocationCallbacks* memory, VkFramebuffer* made)
    {
        VkResult result = s_Vk.CreateFramebuffer(device, about, memory, made);
        if (result == VK_SUCCESS && about->attachmentCount == 1 && about->pAttachments != NULL)
        {
            Locked locked(&s_CopyLock);
            s_Targets[*made] = { about->pAttachments[0], about->width, about->height };
        }
        return result;
    }

    VKAPI_ATTR void VKAPI_CALL OnDestroyFramebuffer(VkDevice device, VkFramebuffer framebuffer, const VkAllocationCallbacks* memory)
    {
        {
            Locked locked(&s_CopyLock);
            s_Targets.erase(framebuffer);
        }
        s_Vk.DestroyFramebuffer(device, framebuffer, memory);
    }

    VKAPI_ATTR void VKAPI_CALL OnBeginRenderPass(VkCommandBuffer commands, const VkRenderPassBeginInfo* about, VkSubpassContents contents)
    {
        {
            Locked locked(&s_CopyLock);
            auto target = s_Targets.find(about->framebuffer);
            if (target != s_Targets.end() && s_View != VK_NULL_HANDLE && target->second.view == s_View)
            {
                s_Drawing = commands;
                s_DrawnTo = target->second;
            }
        }
        Hurry();
        s_Vk.CmdBeginRenderPass(commands, about, contents);
    }

    // The emulator has s_QueueLock, by OnLockQueue.
    VKAPI_ATTR VkResult VKAPI_CALL OnSubmit(VkQueue queue, uint32_t count, const VkSubmitInfo* work, VkFence fence)
    {
        Hurry();
        VkResult result = s_Vk.QueueSubmit(queue, count, work, fence);
        if (result != VK_SUCCESS)
            return result;
        Locked locked(&s_CopyLock);
        for (uint32_t i = 0; i < count; i++)
        {
            for (uint32_t j = 0; j < work[i].commandBufferCount && s_Drawing != VK_NULL_HANDLE; j++)
            {
                if (work[i].pCommandBuffers[j] != s_Drawing)
                    continue;
                s_Drawing = VK_NULL_HANDLE;
                s_SinceCopy = 0;
                CopyPicture(s_DrawnTo.width, s_DrawnTo.height);
            }
        }
        return result;
    }

    PFN_vkVoidFunction Ours(const char* name)
    {
        if (strcmp(name, "vkCreateFramebuffer") == 0)
            return (PFN_vkVoidFunction)OnCreateFramebuffer;
        if (strcmp(name, "vkDestroyFramebuffer") == 0)
            return (PFN_vkVoidFunction)OnDestroyFramebuffer;
        if (strcmp(name, "vkCmdBeginRenderPass") == 0)
            return (PFN_vkVoidFunction)OnBeginRenderPass;
        if (strcmp(name, "vkQueueSubmit") == 0)
            return (PFN_vkVoidFunction)OnSubmit;
        if (strcmp(name, "vkCreateGraphicsPipelines") == 0)
            return (PFN_vkVoidFunction)OnCreatePipelines;
        if (strcmp(name, "vkDestroyPipeline") == 0)
            return (PFN_vkVoidFunction)OnDestroyPipeline;
        if (strcmp(name, "vkCmdBindPipeline") == 0)
            return (PFN_vkVoidFunction)OnBindPipeline;
        if (strcmp(name, "vkCmdDraw") == 0)
            return (PFN_vkVoidFunction)OnDraw;
        if (strcmp(name, "vkCmdDrawIndexed") == 0)
            return (PFN_vkVoidFunction)OnDrawIndexed;
        if (strcmp(name, "vkDestroyShaderModule") == 0)
            return (PFN_vkVoidFunction)OnDestroyShader;
        if (strcmp(name, "vkDestroyPipelineLayout") == 0)
            return (PFN_vkVoidFunction)OnDestroyLayout;
        if (strcmp(name, "vkDestroyRenderPass") == 0)
            return (PFN_vkVoidFunction)OnDestroyRenderPass;
        if (strcmp(name, "vkCreatePipelineCache") == 0)
            return (PFN_vkVoidFunction)OnCreateStore;
        if (strcmp(name, "vkDestroyPipelineCache") == 0)
            return (PFN_vkVoidFunction)OnDestroyStore;
        return NULL;
    }

    VKAPI_ATTR PFN_vkVoidFunction VKAPI_CALL OnFindForDevice(VkDevice device, const char* name)
    {
        PFN_vkVoidFunction ours = Ours(name);
        return ours != NULL ? ours : s_Vk.GetDeviceProcAddr(device, name);
    }

    VKAPI_ATTR PFN_vkVoidFunction VKAPI_CALL OnFind(VkInstance instance, const char* name)
    {
        if (strcmp(name, "vkGetInstanceProcAddr") == 0)
            return (PFN_vkVoidFunction)OnFind;
        if (strcmp(name, "vkGetDeviceProcAddr") == 0)
            return (PFN_vkVoidFunction)OnFindForDevice;
        PFN_vkVoidFunction ours = Ours(name);
        return ours != NULL ? ours : s_Vk.GetInstanceProcAddr(instance, name);
    }

    // ---- What the emulator asks of the app ----

    void OnSetImage(void*, const retro_vulkan_image* image, uint32_t, const VkSemaphore*, uint32_t)
    {
        Locked locked(&s_CopyLock);
        s_Image = image->create_info.image;
        s_View = image->image_view;
    }

    // It's asked before each picture is drawn: not until the chip has caught up, or the game would run ever farther ahead of it.
    void OnWaitForChip(void*)
    {
        for (int i = 0; i < 200; i++)
        {
            int underWay = 0;
            {
                Locked locked(&s_CopyLock);
                LookWhatIsDone();
                for (Copy& each : s_Copies)
                    underWay += each.isUnderWay;
            }
            if (underWay < k_Copies - 1)
                return;
            timespec moment = { 0, 500000 };
            double from = Now();
            nanosleep(&moment, NULL);
            s_Waited = s_Waited + (Now() - from);
        }
    }

    uint32_t OnGetIndex(void*) { return 0; }
    uint32_t OnGetIndexMask(void*) { return 1; }
    void OnSetCommands(void*, uint32_t, const VkCommandBuffer*) {}
    void OnSetSignal(void*, VkSemaphore) {}
    void OnLockQueue(void*) { pthread_mutex_lock(&s_QueueLock); }
    void OnUnlockQueue(void*) { pthread_mutex_unlock(&s_QueueLock); }

    // A picture is announced.
    void OnPicture(unsigned width, unsigned height)
    {
        {
            Locked builds(&s_BuildLock);
            s_PatienceLeft = k_Patience;
        }
        Locked queue(&s_QueueLock);
        Locked locked(&s_CopyLock);
        if (++s_SinceCopy > k_Missed)
            CopyPicture(width, height);
    }

    // ---- Beginning and ending ----

    // Once the emulator is done with it, on the game's thread.
    void End()
    {
        {
            Locked locked(&s_CopyLock);
            s_IsOn = false;
            // Unity may be in the middle of one.
            for (Copy& each : s_Copies)
            {
                while (each.isTaken)
                    pthread_cond_wait(&s_Taken, &s_CopyLock);
            }
        }
        if (s_Device.device != VK_NULL_HANDLE)
        {
            if (s_Vk.DeviceWaitIdle != NULL)
                s_Vk.DeviceWaitIdle(s_Device.device);
            StopBuilders();
            for (Copy& copy : s_Copies)
            {
                FreeBuffer(copy);
                if (copy.fence != VK_NULL_HANDLE)
                    s_Vk.DestroyFence(s_Device.device, copy.fence, NULL);
                copy = Copy();
            }
            if (s_Pool != VK_NULL_HANDLE)
                s_Vk.DestroyCommandPool(s_Device.device, s_Pool, NULL);
            if (s_Vk.DestroyDevice != NULL)
                s_Vk.DestroyDevice(s_Device.device, NULL);
        }
        if (s_Instance != VK_NULL_HANDLE && s_Vk.DestroyInstance != NULL)
            s_Vk.DestroyInstance(s_Instance, NULL);
        s_Pool = VK_NULL_HANDLE;
        s_Device = retro_vulkan_context();
        s_Instance = VK_NULL_HANDLE;
        s_Targets.clear();
        s_Image = VK_NULL_HANDLE;
        s_View = VK_NULL_HANDLE;
        s_Drawing = VK_NULL_HANDLE;
        s_Turn = 0;
        s_SinceCopy = 0;
    }

    bool MakeDevice(const retro_hw_render_context_negotiation_interface_vulkan* asked)
    {
        PFN_vkCreateInstance create = (PFN_vkCreateInstance)s_Vk.GetInstanceProcAddr(VK_NULL_HANDLE, "vkCreateInstance");
        if (create == NULL)
            return false;
        // The emulator turns on showing pictures by itself, which has this for its other half.
        const char* extension = "VK_KHR_surface";
        VkInstanceCreateInfo about = { VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO };
        about.pApplicationInfo = asked->get_application_info != NULL ? asked->get_application_info() : NULL;
        about.enabledExtensionCount = 1;
        about.ppEnabledExtensionNames = &extension;
        if (create(&about, NULL, &s_Instance) != VK_SUCCESS)
        {
            s_Instance = VK_NULL_HANDLE;
            return false;
        }
#define GPU_FIND(name) if ((s_Vk.name = (PFN_vk##name)s_Vk.GetInstanceProcAddr(s_Instance, "vk" #name)) == NULL) return false;
        GPU_INSTANCE(GPU_FIND)
#undef GPU_FIND
        uint32_t count = 1;
        VkPhysicalDevice gpu = VK_NULL_HANDLE;
        VkResult found = s_Vk.EnumeratePhysicalDevices(s_Instance, &count, &gpu);
        if ((found != VK_SUCCESS && found != VK_INCOMPLETE) || count == 0)
            return false;
        VkPhysicalDeviceFeatures none = {};
        if (!asked->create_device(&s_Device, s_Instance, gpu, VK_NULL_HANDLE, OnFind, NULL, 0, NULL, 0, &none) || s_Device.device == VK_NULL_HANDLE)
        {
            s_Device = retro_vulkan_context();
            return false;
        }
#define GPU_FIND(name) if ((s_Vk.name = (PFN_vk##name)s_Vk.GetDeviceProcAddr(s_Device.device, "vk" #name)) == NULL) return false;
        GPU_DEVICE(GPU_FIND)
#undef GPU_FIND
        VkCommandPoolCreateInfo pool = { VK_STRUCTURE_TYPE_COMMAND_POOL_CREATE_INFO };
        pool.flags = VK_COMMAND_POOL_CREATE_RESET_COMMAND_BUFFER_BIT;
        pool.queueFamilyIndex = s_Device.queue_family_index;
        if (s_Vk.CreateCommandPool(s_Device.device, &pool, NULL, &s_Pool) != VK_SUCCESS)
            return false;
        for (Copy& copy : s_Copies)
        {
            VkCommandBufferAllocateInfo commands = { VK_STRUCTURE_TYPE_COMMAND_BUFFER_ALLOCATE_INFO };
            commands.commandPool = s_Pool;
            commands.level = VK_COMMAND_BUFFER_LEVEL_PRIMARY;
            commands.commandBufferCount = 1;
            VkFenceCreateInfo fence = { VK_STRUCTURE_TYPE_FENCE_CREATE_INFO };
            if (s_Vk.AllocateCommandBuffers(s_Device.device, &commands, &copy.commands) != VK_SUCCESS ||
                s_Vk.CreateFence(s_Device.device, &fence, NULL, &copy.fence) != VK_SUCCESS)
                return false;
        }
        return true;
    }

    // Gets the chip ready the way the emulator asked, with the MoltenVK at this path. On the game's thread, before the emulator draws.
    // store: the file for what's been built for this game (KeepBuilds).
    bool Begin(const std::string& path, const std::string& store, const retro_hw_render_context_negotiation_interface_vulkan* asked)
    {
        if (asked == NULL || asked->create_device == NULL)
            return false;
#ifndef _WIN32
        // As the emulator has them in its own app: only problems are logged, a chip that stopped is tried again, and it's made ready for the game's drawing
        // on as many of the phone's cores as there are.
        setenv("MVK_CONFIG_LOG_LEVEL", "1", 1);
        setenv("MVK_CONFIG_RESUME_LOST_DEVICE", "1", 1);
        setenv("MVK_CONFIG_SHOULD_MAXIMIZE_CONCURRENT_COMPILATION", "1", 1);
#endif
        s_Vk = Calls();
        s_StorePath = store;
        // Never closed again: MoltenVK stays in memory for the next game.
        void* library = dlopen(path.c_str(), RTLD_NOW | RTLD_LOCAL);
        if (library != NULL)
            s_Vk.GetInstanceProcAddr = (PFN_vkGetInstanceProcAddr)dlsym(library, "vkGetInstanceProcAddr");
        if (s_Vk.GetInstanceProcAddr == NULL || !MakeDevice(asked))
        {
            End();
            return false;
        }
        s_Interface = retro_hw_render_interface_vulkan();
        s_Interface.interface_type = RETRO_HW_RENDER_INTERFACE_VULKAN;
        s_Interface.interface_version = RETRO_HW_RENDER_INTERFACE_VULKAN_VERSION;
        s_Interface.handle = &s_Interface;
        s_Interface.instance = s_Instance;
        s_Interface.gpu = s_Device.gpu;
        s_Interface.device = s_Device.device;
        s_Interface.get_device_proc_addr = OnFindForDevice;
        s_Interface.get_instance_proc_addr = OnFind;
        s_Interface.queue = s_Device.queue;
        s_Interface.queue_index = s_Device.queue_family_index;
        s_Interface.set_image = OnSetImage;
        s_Interface.get_sync_index = OnGetIndex;
        s_Interface.get_sync_index_mask = OnGetIndexMask;
        s_Interface.set_command_buffers = OnSetCommands;
        s_Interface.wait_sync_index = OnWaitForChip;
        s_Interface.lock_queue = OnLockQueue;
        s_Interface.unlock_queue = OnUnlockQueue;
        s_Interface.set_signal_semaphore = OnSetSignal;
        StartBuilders();
        s_IsOn = true;
        return true;
    }
}
