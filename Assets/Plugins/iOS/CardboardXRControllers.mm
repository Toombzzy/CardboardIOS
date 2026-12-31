// Bluetooth game controllers, such as Nintendo's Joy-Cons and Switch Pro Controller, for Controllers.cs:
// how many are connected, their names and batteries, and what's pressed. iOS pairs them itself, in its
// own Settings; from iOS 16 that includes Nintendo's. Read by the names of the buttons, since one
// Joy-Con held sideways has only some of what a whole controller has. Called on the main thread.

#import <Foundation/Foundation.h>
#import <GameController/GameController.h>

static GCController* ControllerAt(int index)
{
    NSArray<GCController*>* controllers = GCController.controllers;
    return index >= 0 && index < (int)controllers.count ? controllers[index] : nil;
}

extern "C" int CardboardXR_ControllerCount()
{
    return (int)GCController.controllers.count;
}

// Unity frees what it's given with free().
extern "C" char* CardboardXR_ControllerName(int index)
{
    GCController* controller = ControllerAt(index);
    NSString* name = controller.vendorName;
    if (name.length == 0)
        name = controller.productCategory;
    return strdup(name.length == 0 ? "Controller" : name.UTF8String);
}

// Fills seven values: the buttons as bits (PadButtons in Controllers.cs), the battery from 0 to 1 or -1 if
// it isn't told, 1 while charging, and the left and then the right stick, across and up. 0 if it has gone.
extern "C" int CardboardXR_ControllerRead(int index, float* values)
{
    GCController* controller = ControllerAt(index);
    if (controller == nil)
        return 0;
    GCPhysicalInputProfile* profile = controller.physicalInputProfile;
    // iOS has a use of its own for Home, and keeps it unless it's asked not to.
    GCControllerButtonInput* home = profile.buttons[GCInputButtonHome];
    if (home != nil && home.preferredSystemGestureState != GCSystemGestureStateDisabled)
        home.preferredSystemGestureState = GCSystemGestureStateDisabled;
    NSArray<NSString*>* names = @[
        GCInputButtonA, GCInputButtonB, GCInputButtonX, GCInputButtonY,
        GCInputLeftShoulder, GCInputRightShoulder, GCInputLeftTrigger, GCInputRightTrigger,
        GCInputButtonMenu, GCInputButtonOptions, GCInputButtonHome,
        GCInputLeftThumbstickButton, GCInputRightThumbstickButton
    ];
    int buttons = 0;
    for (int i = 0; i < (int)names.count; i++)
    {
        if (profile.buttons[names[i]].isPressed)
            buttons |= 1 << i;
    }
    GCControllerDirectionPad* pad = profile.dpads[GCInputDirectionPad];
    if (pad.up.isPressed)
        buttons |= 1 << 13;
    if (pad.down.isPressed)
        buttons |= 1 << 14;
    if (pad.left.isPressed)
        buttons |= 1 << 15;
    if (pad.right.isPressed)
        buttons |= 1 << 16;
    GCControllerDirectionPad* left = profile.dpads[GCInputLeftThumbstick];
    GCControllerDirectionPad* right = profile.dpads[GCInputRightThumbstick];
    GCDeviceBattery* battery = controller.battery;
    BOOL told = battery != nil && (battery.batteryState != GCDeviceBatteryStateUnknown || battery.batteryLevel > 0);
    values[0] = (float)buttons;
    values[1] = told ? battery.batteryLevel : -1;
    values[2] = told && battery.batteryState == GCDeviceBatteryStateCharging ? 1 : 0;
    values[3] = left == nil ? 0 : left.xAxis.value;
    values[4] = left == nil ? 0 : left.yAxis.value;
    values[5] = right == nil ? 0 : right.xAxis.value;
    values[6] = right == nil ? 0 : right.yAxis.value;
    return 1;
}
