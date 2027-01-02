// SPDX-License-Identifier: GPL-3.0-or-later
// Put before each of moonlight-common-c's files: its threads only wait for the network and pass on what came, and have to do that at once. iOS would run them after the app's other work,
// such as finding hands, and a picture that waits for its turn is a picture that comes late.
#pragma once

#include <pthread.h>
#include <pthread/qos.h>

#define pthread_attr_init(attr) (pthread_attr_init(attr), pthread_attr_set_qos_class_np(attr, QOS_CLASS_USER_INTERACTIVE, 0))
