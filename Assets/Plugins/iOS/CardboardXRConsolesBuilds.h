// Builds what an emulator draws with on threads of its own, for CardboardXRConsolesVulkan.h, which is the only file that includes this, inside its namespace.
//   A game draws with hundreds of pipelines: small programs for the graphics chip, each of which takes the phone from a few to a few hundred
// milliseconds to make. The 3DS's emulator makes each as the game first needs it and waits, and the whole game stood still for that long, over and
// over on a new track. It can go on meanwhile, but its libretro version has no setting for that. So here it's told at once that a pipeline is there. If it
// isn't yet when it's drawn with, what it draws is left out until it is, for a picture or a few. Whatever is only a few points is waited for: that's whole
// pictures and flat parts of menus, which may be drawn only once.
//   What's been built is also kept in a file when the game is paused. The emulator only does that as the game ends, which it never does if the app is closed first.
#pragma once

    // As many points at most are waited for: two triangles.
    const uint32_t k_AlwaysDrawn = 6;
    // How long all of the others in one picture may keep it waiting together, in seconds.
    const double k_Patience = 0.005;
    const int k_Builders = 2;
    // VK_PIPELINE_CREATE_FAIL_ON_PIPELINE_COMPILE_REQUIRED_BIT, which is newer than the header here.
    const VkPipelineCreateFlags k_FailIfNotBuilt = 0x100;

    enum BuildState { Waiting, Building, Ready, Broken };

    // One pipeline, with a copy of all it's made from. The emulator has its address for a handle.
    struct Build
    {
        VkPipeline real = VK_NULL_HANDLE;
        BuildState state = Waiting;
        VkPipelineCache cache = VK_NULL_HANDLE;
        VkGraphicsPipelineCreateInfo about = {};
        std::vector<VkPipelineShaderStageCreateInfo> stages;
        std::vector<std::string> names;
        VkPipelineVertexInputStateCreateInfo vertices = {};
        std::vector<VkVertexInputBindingDescription> bindings;
        std::vector<VkVertexInputAttributeDescription> attributes;
        VkPipelineInputAssemblyStateCreateInfo assembly = {};
        VkPipelineViewportStateCreateInfo viewport = {};
        std::vector<VkViewport> viewports;
        std::vector<VkRect2D> scissors;
        VkPipelineRasterizationStateCreateInfo raster = {};
        VkPipelineMultisampleStateCreateInfo samples = {};
        VkPipelineDepthStencilStateCreateInfo depth = {};
        VkPipelineColorBlendStateCreateInfo blend = {};
        std::vector<VkPipelineColorBlendAttachmentState> blends;
        VkPipelineDynamicStateCreateInfo dynamic = {};
        std::vector<VkDynamicState> dynamics;
    };

    // What a list of commands was told to draw with that wasn't ready then.
    struct Bound
    {
        VkCommandBuffer commands;
        Build* build;
    };

    pthread_mutex_t s_BuildLock = PTHREAD_MUTEX_INITIALIZER;
    pthread_cond_t s_BuildChanged = PTHREAD_COND_INITIALIZER;
    // All guarded by s_BuildLock, but for s_IsAnyBound, which is only looked at first.
    std::set<Build*> s_Builds;
    std::deque<Build*> s_ToBuild;
    std::vector<Bound> s_Bound;
    std::atomic<bool> s_IsAnyBound{false};
    int s_UnderWay;
    bool s_StopBuilding;
    double s_PatienceLeft = k_Patience;
    pthread_t s_Builders[k_Builders];
    int s_BuilderCount;
    // The emulator's store of what's been built, and the file a copy of it is kept in.
    VkPipelineCache s_Store = VK_NULL_HANDLE;
    std::string s_StorePath;
    int s_BuiltSinceKept;
    // For the log and the test: made, waited for, and draws left out.
    int s_MadeCount, s_WaitedCount, s_LeftOut;

    // ---- Copying what one is made from ----

    // Whether all of it is known here. If not it's built at once.
    bool CanCopy(const VkGraphicsPipelineCreateInfo& a)
    {
        if (a.pNext != NULL || a.pTessellationState != NULL || a.basePipelineHandle != VK_NULL_HANDLE)
            return false;
        for (uint32_t i = 0; i < a.stageCount; i++)
        {
            if (a.pStages[i].pNext != NULL || a.pStages[i].pSpecializationInfo != NULL)
                return false;
        }
#define GPU_PLAIN(part) (a.part == NULL || a.part->pNext == NULL)
        return GPU_PLAIN(pVertexInputState) && GPU_PLAIN(pInputAssemblyState) && GPU_PLAIN(pViewportState) && GPU_PLAIN(pRasterizationState) &&
            GPU_PLAIN(pMultisampleState) && GPU_PLAIN(pDepthStencilState) && GPU_PLAIN(pColorBlendState) && GPU_PLAIN(pDynamicState) &&
            (a.pMultisampleState == NULL || a.pMultisampleState->pSampleMask == NULL);
#undef GPU_PLAIN
    }

    template <typename T> const T* Keep(std::vector<T>& into, const T* from, uint32_t count)
    {
        if (from == NULL)
            return NULL;
        into.assign(from, from + count);
        return into.data();
    }

    void CopyInto(Build& to, const VkGraphicsPipelineCreateInfo& from)
    {
        to.about = from;
        // It would only say that it isn't built yet.
        to.about.flags &= ~k_FailIfNotBuilt;
        to.about.pStages = Keep(to.stages, from.pStages, from.stageCount);
        to.names.reserve(from.stageCount);
        for (VkPipelineShaderStageCreateInfo& stage : to.stages)
        {
            to.names.push_back(stage.pName);
            stage.pName = to.names.back().c_str();
        }
        if (from.pVertexInputState != NULL)
        {
            to.vertices = *from.pVertexInputState;
            to.vertices.pVertexBindingDescriptions = Keep(to.bindings, to.vertices.pVertexBindingDescriptions, to.vertices.vertexBindingDescriptionCount);
            to.vertices.pVertexAttributeDescriptions = Keep(to.attributes, to.vertices.pVertexAttributeDescriptions, to.vertices.vertexAttributeDescriptionCount);
            to.about.pVertexInputState = &to.vertices;
        }
        if (from.pViewportState != NULL)
        {
            to.viewport = *from.pViewportState;
            to.viewport.pViewports = Keep(to.viewports, to.viewport.pViewports, to.viewport.viewportCount);
            to.viewport.pScissors = Keep(to.scissors, to.viewport.pScissors, to.viewport.scissorCount);
            to.about.pViewportState = &to.viewport;
        }
        if (from.pColorBlendState != NULL)
        {
            to.blend = *from.pColorBlendState;
            to.blend.pAttachments = Keep(to.blends, to.blend.pAttachments, to.blend.attachmentCount);
            to.about.pColorBlendState = &to.blend;
        }
        if (from.pDynamicState != NULL)
        {
            to.dynamic = *from.pDynamicState;
            to.dynamic.pDynamicStates = Keep(to.dynamics, to.dynamic.pDynamicStates, to.dynamic.dynamicStateCount);
            to.about.pDynamicState = &to.dynamic;
        }
#define GPU_COPY(part, own) if (from.part != NULL) { to.own = *from.part; to.about.part = &to.own; }
        GPU_COPY(pInputAssemblyState, assembly)
        GPU_COPY(pRasterizationState, raster)
        GPU_COPY(pMultisampleState, samples)
        GPU_COPY(pDepthStencilState, depth)
#undef GPU_COPY
    }

    // ---- Building ----

    // The phone's fast cores are for those the user waits for. The emulator's own threads ask for nothing, and may be put on the slow ones.
    void Hurry()
    {
#ifdef __APPLE__
        static thread_local bool s_Asked;
        if (!s_Asked)
            pthread_set_qos_class_self_np(QOS_CLASS_USER_INTERACTIVE, 0);
        s_Asked = true;
#endif
    }

    // With s_BuildLock held, which is let go meanwhile. It's no longer in s_ToBuild.
    void Make(Build* build)
    {
        build->state = Building;
        s_UnderWay++;
        pthread_mutex_unlock(&s_BuildLock);
        VkPipeline made = VK_NULL_HANDLE;
        VkResult result = s_Vk.CreateGraphicsPipelines(s_Device.device, build->cache, 1, &build->about, NULL, &made);
        pthread_mutex_lock(&s_BuildLock);
        build->real = made;
        build->state = result == VK_SUCCESS ? Ready : Broken;
        s_UnderWay--;
        s_BuiltSinceKept++;
        s_MadeCount++;
        if (result != VK_SUCCESS)
            fprintf(stderr, "[Consoles] A pipeline couldn't be built: %d\n", (int)result);
        pthread_cond_broadcast(&s_BuildChanged);
    }

    void* BuildThem(void*)
    {
        pthread_mutex_lock(&s_BuildLock);
        while (!s_StopBuilding)
        {
            if (s_ToBuild.empty())
            {
                pthread_cond_wait(&s_BuildChanged, &s_BuildLock);
                continue;
            }
            Build* next = s_ToBuild.front();
            s_ToBuild.pop_front();
            Make(next);
        }
        pthread_mutex_unlock(&s_BuildLock);
        return NULL;
    }

    void TakeOut(Build* build)
    {
        for (auto each = s_ToBuild.begin(); each != s_ToBuild.end(); ++each)
        {
            if (*each == build)
            {
                s_ToBuild.erase(each);
                return;
            }
        }
    }

    // Until it's built. On this thread if no other has begun. With s_BuildLock held.
    void Finish(Build* build)
    {
        if (build->state == Waiting)
        {
            TakeOut(build);
            Make(build);
        }
        while (build->state == Building)
            pthread_cond_wait(&s_BuildChanged, &s_BuildLock);
    }

    // Until all are, before anything that one may be made from goes.
    void FinishAll()
    {
        Locked locked(&s_BuildLock);
        while (!s_ToBuild.empty())
            Finish(s_ToBuild.front());
        while (s_UnderWay > 0)
            pthread_cond_wait(&s_BuildChanged, &s_BuildLock);
    }

    double Seconds()
    {
        timespec now;
        clock_gettime(CLOCK_REALTIME, &now);
        return now.tv_sec + now.tv_nsec * 1e-9;
    }

    // Next, and waited for while this picture has any patience left. With s_BuildLock held.
    void WaitABit(Build* build)
    {
        if (build->state == Waiting && s_ToBuild.front() != build)
        {
            TakeOut(build);
            s_ToBuild.push_front(build);
        }
        double began = Seconds();
        while (build->state < Ready)
        {
            double left = s_PatienceLeft - (Seconds() - began);
            if (left <= 0)
                break;
            double until = Seconds() + left;
            timespec at = { (time_t)until, (long)((until - floor(until)) * 1e9) };
            pthread_cond_timedwait(&s_BuildChanged, &s_BuildLock, &at);
        }
        s_PatienceLeft = fmax(0, s_PatienceLeft - fmax(0, Seconds() - began));
        s_WaitedCount++;
    }

    // With s_BuildLock held.
    void Unbind(VkCommandBuffer commands, Build* build)
    {
        for (size_t i = s_Bound.size(); i-- > 0;)
        {
            if (s_Bound[i].commands == commands || s_Bound[i].build == build)
                s_Bound.erase(s_Bound.begin() + i);
        }
        s_IsAnyBound = !s_Bound.empty();
    }

    // Whether this may be drawn now: with what it's drawn with ready, which the commands are then told.
    bool IsReady(VkCommandBuffer commands, uint32_t points)
    {
        if (!s_IsAnyBound)
            return true;
        Locked locked(&s_BuildLock);
        size_t at = 0;
        while (at < s_Bound.size() && s_Bound[at].commands != commands)
            at++;
        if (at == s_Bound.size())
            return true;
        Build* build = s_Bound[at].build;
        if (build->state < Ready)
        {
            if (points <= k_AlwaysDrawn)
                Finish(build);
            else
                WaitABit(build);
        }
        if (build->state != Ready)
        {
            s_LeftOut++;
            return false;
        }
        s_Vk.CmdBindPipeline(commands, VK_PIPELINE_BIND_POINT_GRAPHICS, build->real);
        Unbind(commands, NULL);
        return true;
    }

    // ---- What the emulator calls ----

    VKAPI_ATTR VkResult VKAPI_CALL OnCreatePipelines(VkDevice device, VkPipelineCache cache, uint32_t count, const VkGraphicsPipelineCreateInfo* about,
        const VkAllocationCallbacks*, VkPipeline* made)
    {
        VkResult all = VK_SUCCESS;
        for (uint32_t i = 0; i < count; i++)
        {
            Build* build = new Build();
            made[i] = VK_NULL_HANDLE;
            if (s_BuilderCount > 0 && CanCopy(about[i]))
            {
                build->cache = cache;
                CopyInto(*build, about[i]);
            }
            else
            {
                VkResult result = s_Vk.CreateGraphicsPipelines(device, cache, 1, &about[i], NULL, &build->real);
                if (result != VK_SUCCESS)
                {
                    delete build;
                    all = result;
                    continue;
                }
                build->state = Ready;
            }
            Locked locked(&s_BuildLock);
            s_Builds.insert(build);
            if (build->state == Waiting)
            {
                s_ToBuild.push_back(build);
                pthread_cond_broadcast(&s_BuildChanged);
            }
            made[i] = (VkPipeline)(uintptr_t)build;
        }
        return all;
    }

    VKAPI_ATTR void VKAPI_CALL OnDestroyPipeline(VkDevice device, VkPipeline pipeline, const VkAllocationCallbacks* memory)
    {
        Build* build = (Build*)(uintptr_t)pipeline;
        pthread_mutex_lock(&s_BuildLock);
        bool isOurs = s_Builds.erase(build) > 0;
        if (isOurs)
        {
            TakeOut(build);
            while (build->state == Building)
                pthread_cond_wait(&s_BuildChanged, &s_BuildLock);
            Unbind(VK_NULL_HANDLE, build);
        }
        pthread_mutex_unlock(&s_BuildLock);
        // Others, for reckoning rather than drawing, are as the chip made them.
        if (!isOurs)
            s_Vk.DestroyPipeline(device, pipeline, memory);
        else if (build->real != VK_NULL_HANDLE)
            s_Vk.DestroyPipeline(device, build->real, NULL);
        if (isOurs)
            delete build;
    }

    VKAPI_ATTR void VKAPI_CALL OnBindPipeline(VkCommandBuffer commands, VkPipelineBindPoint point, VkPipeline pipeline)
    {
        if (point == VK_PIPELINE_BIND_POINT_GRAPHICS)
        {
            Locked locked(&s_BuildLock);
            Build* build = (Build*)(uintptr_t)pipeline;
            if (!s_Bound.empty())
                Unbind(commands, NULL);
            if (build->state != Ready)
            {
                s_Bound.push_back({ commands, build });
                s_IsAnyBound = true;
                return;
            }
            pipeline = build->real;
        }
        s_Vk.CmdBindPipeline(commands, point, pipeline);
    }

    VKAPI_ATTR void VKAPI_CALL OnDraw(VkCommandBuffer commands, uint32_t points, uint32_t times, uint32_t first, uint32_t firstTime)
    {
        if (IsReady(commands, points))
            s_Vk.CmdDraw(commands, points, times, first, firstTime);
    }

    VKAPI_ATTR void VKAPI_CALL OnDrawIndexed(VkCommandBuffer commands, uint32_t points, uint32_t times, uint32_t first, int32_t offset, uint32_t firstTime)
    {
        if (IsReady(commands, points))
            s_Vk.CmdDrawIndexed(commands, points, times, first, offset, firstTime);
    }

    VKAPI_ATTR void VKAPI_CALL OnDestroyShader(VkDevice device, VkShaderModule shader, const VkAllocationCallbacks* memory)
    {
        FinishAll();
        s_Vk.DestroyShaderModule(device, shader, memory);
    }

    VKAPI_ATTR void VKAPI_CALL OnDestroyLayout(VkDevice device, VkPipelineLayout layout, const VkAllocationCallbacks* memory)
    {
        FinishAll();
        s_Vk.DestroyPipelineLayout(device, layout, memory);
    }

    VKAPI_ATTR void VKAPI_CALL OnDestroyRenderPass(VkDevice device, VkRenderPass pass, const VkAllocationCallbacks* memory)
    {
        FinishAll();
        s_Vk.DestroyRenderPass(device, pass, memory);
    }

    // ---- Keeping them ----

    std::vector<uint8_t> ReadStore()
    {
        std::vector<uint8_t> kept;
        FILE* file = s_StorePath.empty() ? NULL : fopen(s_StorePath.c_str(), "rb");
        if (file == NULL)
            return kept;
        fseek(file, 0, SEEK_END);
        long size = ftell(file);
        rewind(file);
        kept.resize(size > 0 ? (size_t)size : 0);
        if (fread(kept.data(), 1, kept.size(), file) != kept.size())
            kept.clear();
        fclose(file);
        return kept;
    }

    // The emulator's own file has less in it if the app was closed in the middle of a game. Each begins with which chip and MoltenVK it's for.
    VKAPI_ATTR VkResult VKAPI_CALL OnCreateStore(VkDevice device, const VkPipelineCacheCreateInfo* about, const VkAllocationCallbacks* memory, VkPipelineCache* made)
    {
        const size_t header = 32;
        std::vector<uint8_t> kept = ReadStore();
        VkPipelineCacheCreateInfo ours = *about;
        ours.initialDataSize = kept.size();
        ours.pInitialData = kept.data();
        bool isBetter = kept.size() > header && kept.size() > about->initialDataSize &&
            (about->initialDataSize < header || memcmp(kept.data(), about->pInitialData, header) == 0);
        VkResult result = isBetter ? s_Vk.CreatePipelineCache(device, &ours, memory, made) : VK_ERROR_UNKNOWN;
        if (result != VK_SUCCESS)
            result = s_Vk.CreatePipelineCache(device, about, memory, made);
        if (result == VK_SUCCESS)
            s_Store = *made;
        return result;
    }

    VKAPI_ATTR void VKAPI_CALL OnDestroyStore(VkDevice device, VkPipelineCache store, const VkAllocationCallbacks* memory)
    {
        FinishAll();
        if (store == s_Store)
            s_Store = VK_NULL_HANDLE;
        s_Vk.DestroyPipelineCache(device, store, memory);
    }

    // What's been built so far, in its file. On the game's thread, while the game rests.
    void KeepBuilds()
    {
        int built;
        {
            Locked locked(&s_BuildLock);
            if (s_Store == VK_NULL_HANDLE || s_StorePath.empty() || s_BuiltSinceKept == 0)
                return;
            built = s_BuiltSinceKept;
        }
        size_t size = 0;
        if (s_Vk.GetPipelineCacheData(s_Device.device, s_Store, &size, NULL) != VK_SUCCESS || size == 0)
            return;
        std::vector<uint8_t> data(size);
        // More may have been built between the two, which then doesn't fit: next time.
        if (s_Vk.GetPipelineCacheData(s_Device.device, s_Store, &size, data.data()) != VK_SUCCESS)
            return;
        std::string fresh = s_StorePath + ".new";
        FILE* file = fopen(fresh.c_str(), "wb");
        if (file == NULL)
            return;
        bool written = fwrite(data.data(), 1, size, file) == size;
        written = fclose(file) == 0 && written;
        // A full phone, say: the next pause tries again.
        if (!written || rename(fresh.c_str(), s_StorePath.c_str()) != 0)
        {
            remove(fresh.c_str());
            return;
        }
        {
            Locked locked(&s_BuildLock);
            s_BuiltSinceKept -= built;
        }
        fprintf(stderr, "[Consoles] Kept %d KB of pipelines: %d built, %d waited for, %d draws left out\n", (int)(size / 1024), s_MadeCount, s_WaitedCount, s_LeftOut);
    }

    // ---- Beginning and ending ----

    void StartBuilders()
    {
        s_StopBuilding = false;
        s_MadeCount = s_WaitedCount = s_LeftOut = s_BuiltSinceKept = 0;
        s_PatienceLeft = k_Patience;
        pthread_attr_t attributes;
        pthread_attr_init(&attributes);
        // The compiler goes deep.
        pthread_attr_setstacksize(&attributes, 4 * 1024 * 1024);
#ifdef __APPLE__
        // Before anything that isn't waited for, but after the game and the view.
        pthread_attr_set_qos_class_np(&attributes, QOS_CLASS_USER_INITIATED, 0);
#endif
        while (s_BuilderCount < k_Builders && pthread_create(&s_Builders[s_BuilderCount], &attributes, BuildThem, NULL) == 0)
            s_BuilderCount++;
        pthread_attr_destroy(&attributes);
    }

    void StopBuilders()
    {
        pthread_mutex_lock(&s_BuildLock);
        s_StopBuilding = true;
        s_ToBuild.clear();
        pthread_cond_broadcast(&s_BuildChanged);
        pthread_mutex_unlock(&s_BuildLock);
        while (s_BuilderCount > 0)
            pthread_join(s_Builders[--s_BuilderCount], NULL);
        for (Build* build : s_Builds)
        {
            if (build->real != VK_NULL_HANDLE)
                s_Vk.DestroyPipeline(s_Device.device, build->real, NULL);
            delete build;
        }
        s_Builds.clear();
        s_Bound.clear();
        s_IsAnyBound = false;
        s_Store = VK_NULL_HANDLE;
    }
