# Arcade car

Open `Assets/Scenes/CarPlayground.unity` and press Play. The scene is independent of Steam and the lobby. It includes a slalom, suspension bumps, jump ramps, and movable impact crates.

Controls: **WASD / arrow keys** drive, **Space** handbrakes, **Left Shift** brakes, **R** resets to the start, and **Esc** pauses/resumes input. Holding S while moving forward brakes first, then engages reverse. Losing application focus pauses input; press Esc to resume.

The reusable prefab is `Assets/Prefabs/Vehicles/ArcadeCar.prefab`. Place its root about 0.9 metres above the ground. It contains a 1,200 kg Rigidbody, compound body colliders, four WheelColliders, and separate wheel visual pivots. Wheel ordering is front left, front right, rear left, rear right. Local +Z is forward, +Y is up, and scale should stay at (1, 1, 1).

`ArcadeCarController` accepts `SetInput(throttle, steering, handbrake, brake)`. Throttle and steering range from -1 to 1; brake ranges from 0 to 1. The prefab does not read keyboard input itself. The playground's separate `CarPlaygroundController` supplies keyboard input and reset behavior. A seat, AI, or network driver can use the same API later. Speed limits are metres/second; torque fields are Newton-metres. The speed limits taper engine torque without clamping collision velocity.

Tune power, braking, steering, handbrake grip, anti-roll force, and centre of mass on the controller. Tune spring strength, damping, travel, and tyre friction on the WheelColliders. `GetWorldPose` drives each wheel's position and rotation so suspension, steering, and wheel spin are visible.

`Impact` and `IVehicleImpactReceiver.OnVehicleImpact` expose the car, target collider, contact point/normal, relative velocity, and collision impulse. A future pedestrian component can use these to enable its ragdoll and apply an impulse. Teams, damage, seat interaction, and multiplayer replication are not implemented in this driving prototype. For PurrNet integration, simulate on the chosen authority, pass driver input to it, and replicate both the body and wheel state; call `SetSimulationEnabled(false)` on remote copies. Do not run the playground keyboard driver on every peer.

Editor tools are under **Tools > No Jaywalking**:

- **Create Car Playground** regenerates the prototype prefab, its materials, and the playground scene. It overwrites those generated assets, so keep custom variants separately.
- **Build Car Playground** writes a standalone development build to `Builds/CarPlayground` without changing the main game's scene list.

For the physics regression checks, run that development build with `-batchmode -nographics -vehicle-smoke-test -logFile <path>`. A passing run exits 0 and logs `VEHICLE_PHYSICS_PASS`. Checks exercise suspension settling/bumps, acceleration, visible wheel movement, braking, reverse, steering stability, rear handbrake grip/recovery, and physical impacts. Use `-vehicle-preview` without `-nographics` to also export `car-preview.png` beside the executable. Tests only run with the explicit flag and are excluded from non-development players.
