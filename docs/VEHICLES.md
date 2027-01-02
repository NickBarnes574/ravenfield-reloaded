# Our own vehicles

Nick, 1 Jan 2027: blow off tank tracks, an engine that hurts more than the front, wheels that come off, the driver shot through his port, the gunner taken out with a sabot round. First the M1 Abrams (look and damage plan approved by Nick, 2 Jan 2027), then the T-72 for the enemy, then the first cars: the Humvee for your side and the UAZ for the enemy's (looks approved the same day), then the Willys jeep for yours, then the trucks: the LMTV for your side and the Ural-4320 for the enemy's, then the first troop carriers on tracks, the M2 Bradley and the BMP-2, and the two light ones, the M113 for your side and the MT-LB for the enemy's. This page is also the recipe for the next ones.

**Status: Implemented, Built, Automated-test verified (rules, model files). The Abrams and the T-72 RAN in 0.85.20.530: driving, hits on every part, the broken track and its repair work (docs/vehicles/tests in the project files). The roof gun's view and everything after that run: untested in game.

| File | What |
| --- | --- |
| `VehicleParts.cs` | pure: what a shot meets, what that breaks, crew, repairs, and every number and measure of a vehicle (`VehicleSpec`). `tests/VehiclePartsTests.cs` |
| `OwnVehicles.cs` | `OwnVehicles`: copies the game's tank once and puts our look, boxes and numbers on it. `OwnTank`, on each of them: hits, crew, repairs, tracks, wreck |
| `VehicleCars.cs` | pure: what cars have and tanks don't (wheels, fuel, thin metal, seats), and the numbers of each car |
| `VehicleRockets.cs`, `OwnGrad.cs` | the rocket truck: numbers, tubes and the way of a rocket (pure); its salvos, its load and the one call for maps (`Grads`) |
| `OwnCars.cs` | the same for cars as `OwnVehicles.cs` for tanks, on the game's jeep. `OwnCar`, on each of them: wheels, glass, fire, wreck. What tanks and cars share (repairs, fire, messages) is `OwnParts` in `OwnVehicles.cs` |
| `VehicleCarriers.cs` | pure: what the troop carriers and every small turret have (`VehicleGun`, `VehicleMissile`), and the numbers of the Bradley and the BMP-2 |
| `VehicleTroops.cs` | pure: the numbers of the M113 and the MT-LB, and helpers for walls and benches |
| `VehicleAntiAir.cs` | pure: the Shilka's numbers, and the rules of a radar on a turret (`AntiAirRadar`): what it finds, what breaks it, how the dish leans |
| `VehicleVulcan.cs` | pure: the M163's numbers, and what an open turret needs (`OpenTurret`, `SightAxis`, `Grips`); its sight's rules are `LeadSight` in `VehicleSightModel.cs` |
| `SmallTurrets.cs` | `OwnVehicles.SmallTurret`: a small turret with a fast gun and maybe a missile, for any of our vehicles. The carriers' seats and tracks |
| `VehicleOutline.cs` | the small drawing beside the vehicle panel, and the line that says what holds you up |
| `assets/weapons/abrams.bin` | the model. `expabrams.py` from `abramsgame.py` and `abrams.py` (project files, docs/vehicles/source), then `fixfaces.py` |
| `assets/weapons/t72.bin` | the T-72. `expt72.py` from `t72.py`, same folder, then `fixfaces.py` |
| `assets/weapons/humvee.bin`, `uaz.bin` | `expcar.py humvee` or `uaz` on `car.py`, same folder, then `fixcar.py` |
| `assets/weapons/jeep.bin`, `jeepgun.bin` | the Willys jeep without and with a gun. `expjeep.py` from `jeep.py` on `car.py`, same folder, then `fixcar.py` |
| `assets/weapons/bradley.bin`, `bmp2.bin` | `expifv.py bradley` or `bmp2` from `bradley.py`, `bmp2.py` on `run.py`, same folder, then `fixfaces.py` |
| `assets/weapons/m113.bin`, `mtlb.bin` | `expap.py m113` or `mtlb` from `m113.py`, `mtlb.py` on `carrier.py`, same folder, then `fixap.py` |
| `assets/weapons/shilka.bin` | `expsh.py` from `shilka.py` on `carrier.py`, folder `shilka` in the same place, then `fixap.py`, then `roofsh.py` (the turret roof's underside 4 mm lower, or the list picture shows it black) |
| `assets/weapons/m163.bin` | `expm163.py` from `m163.py` on `m113.py` and `m167.py`, folder `m163` in the same place, then `fixap.py` |
| `assets/weapons/lmtv.bin`, `ural.bin` | `exptruck.py lmtv` or `ural` on `truck.py` and `car.py`, same folder, then `fixcar.py` |
| `VehicleApcs.cs` | pure: what the eight-wheelers add to cars (doors, seats behind armor, a gunner under his gun), and the numbers of the Stryker and the BTR-80 |
| `assets/weapons/stryker.bin`, `btr80.bin` | `expapc.py stryker` or `btr80` from `stryker.py`, `btr80.py` on `apc.py`, same folder, then `fixcar.py`, and for the Stryker `dropunder.py`. `binlookapc.py <id> <out.png> q box` draws the boxes over it |
| `VehicleSnocat.cs`, `OwnTracked.cs` | vehicles on separate tracks and the numbers of the Sno-Cat; the tracks on the vehicle: axles that lean and steer, belts, one coming off |
| `VehicleJoint.cs`, `OwnTwoPart.cs`, `VehicleVityaz.cs` | a vehicle of two parts that bend in the middle: where the rear one goes; that part on the vehicle with its seats, boxes, tracks and rams; the numbers of the Vityaz |
| `VehicleBoats.cs` | pure: what boats have and nothing else does (chambers, how deep it sits), and the numbers of the BL-680 |
| `OwnBoats.cs` | `MakeBoat`: our look, seats and gun on the game's small boat (MARLIN). `OwnBoat`, on each of them: floating, flat chambers, speed, sinking |
| `assets/weapons/bl680.bin` | `expbl680.py <file>` from `bl680.py`, same folder, then `fixcar.py`, `gunarm.py <file> 1428 250` and `insideout.py`. `binlookbl.py` shows the file. Its gun is the PKB (`pkb.bin`, docs/MOUNTED_GUNS.md) |
| `assets/weapons/socr.bin` | `expsocr.py <file>` from `socr.py`, same folder, then `fixcar.py` and `insideout.py`. Its M2 is the mounted one (`m2.bin`) |
| `VehicleHelis.cs` | pure: what helicopters have and nothing else does (`HeliSpec`: two engines, rotors, a copilot, door guns, how it flies when broken), and the numbers of the Black Hawk and the Huey |
| `OwnHelis.cs` | `MakeHeli`: our look, seats and guns on the game's transport helicopter (the Huey's rockets from its attack helicopter). `OwnHelicopter`, on each of them: hits, glass, fire, gliding, spinning, lost rotors, the copilot taking over |
| `assets/weapons/blackhawk.bin`, `huey.bin` | `exphel.py blackhawk` or `huey` on `heli.py`, same folder, then `fixcar.py`. `binlookhel.py` shows the file |
| `assets/weapons/blackhawk_in.bin`, `huey_in.bin` | `expin.py blackhawk` or `huey`, same folder (no `fixcar.py`): the detailed insides, built by `insides.py` for every seat (`EYES`), the cabin included. `filepics.py` shows the files as each seat sees them |
| (part of the two before) | `hueypit.py`: the Huey's panel, console and overhead after stills of Digital Combat Simulator, plain in `cabin`, with all its writing in `huey_in.bin` |
| `assets/weapons/huey_sight.bin` | `sight.py <file>`, same folder (no `fixcar.py`): the Huey pilot's reflex sight (XM60, as in Digital Combat Simulator). Pieces `bracket`, `sight`, `sightglass`, zero on the hinge, as it hangs in front of his eye. `HeliSpec.Sight`, `SightHinge`, `SightGlass`, `SightR`, `SightFold`, `SightTwist` put it in the cockpit; `VehicleSights.PilotAim` brings it down, `OwnVehicles.HangSight` turns it. Glass at 1 degree below level, as the guns point; a changed eye place (`EYE` in `huey.py` and `sight.py`, `EYES` in `insides.py`, `PilotEye`) needs all three files again. |
| `VehicleHelisHind.cs` | The Mi-24 and the Little Bird: numbers only |
| `VehicleHelisHip.cs` | The Mi-17: numbers only |
| `assets/weapons/mi24.bin`, `littlebird.bin` | `expmi.py hind` or `bird` in source/mi24-ah6, then `fixcar.py`. `binlookmi.py` shows the file, also from the seats |
| `VehicleHelisAttack.cs` | pure: `HeliNose` (a gun under the nose) and `HeliMissiles`, and the numbers of the Apache and the SuperCobra |
| `OwnHelisNose.cs` | the gunner of an attack helicopter: the gun from the game's attack helicopter, the guided missiles, cockpit and sight (`OwnNose`) |
| `assets/weapons/apache.bin`, `cobra.bin` | `expatk.py apache` or `supercobra`, folder `apache-supercobra` in the same place, then `fixcar.py`. `binlookatk.py` shows the file, `boxes.py` the boxes over it |
| `assets/weapons/apache_in.bin`, `cobra_in.bin` | `inside.py apache` or `supercobra`, same folder (no `fixcar.py`): the detailed cockpits (`rich.py`: lettering, dials, screens; `more.py`: what each one has of its own) |
| `assets/weapons/mi24_in.bin` | `inside.py hind_in` in source/mi24-ah6 (no `fixcar.py`): the Mi-24's detailed cockpits for pilot and gunner (`hind_in.py`), after stills of the Mi-24P in Digital Combat Simulator. `binseat.py` shows what a seat sees from both files. The plain cockpit others see is the piece `cabin` in `mi24.bin` |
| `assets/weapons/mi17.bin`, `mi17_in.bin` | source/mi17: `expmi17.py` then `fixcar.py`; `inside.py mi17_in` (no `fixcar.py`). `out17.py` and `binseat17.py` show the files from outside and from each seat. The cockpit follows stills of the Mi-8MTV2 in Digital Combat Simulator |
| `tools/gun_lab` | `GUNLAB=vehicle-abrams`, `-t72`, `-bradley`, `-bmp2`, `-m113`, `-mtlb`, `-shilka`, `-m163`, `-humvee`, `-uaz`, `-jeep`, `-jeepgun`, `-lmtv`, `-ural`, `-stryker`, `-btr80`, `-blackhawk`, `-huey`, `-apache`, `-cobra`, `-mi24`, `-littlebird`, `-mi17`, `-bl680`, `-socr` (on a map with a lake) (`vehicle-<Id>` for the next ones); `plane-an26`, `plane-a10` |

## Where it appears

Only on our own maps, in single player, with our guns on. For your side, whatever asks for the game's RHINO gets the Abrams: map spawners, the vehicle spawner, vehicle drops. For the enemy's side a map spawner for tanks gets the T-72. A map can ask for one by name: `OwnVehicles.Named("abrams")` or `("t72")`, like `Mounts.Named`. Mountain Base does not place a tank yet, and no Spec Ops event (convoy, flares, encounters) calls one, so the T-72 does not turn up there by itself. Everywhere else, and in co-op, the game's tank stays.

The Humvee and the UAZ take the place of the game's jeep with a machine gun (RAZORBACK, `JeepMachineGun`) in the same way, and also in the enemy's convoys and vehicle support and when your squad drives in.

The Willys jeep takes the place of the game's jeep without a gun (`Jeep`) on your side, the Ural on the enemy's (map spawners, and the cargo vehicle of a convoy). The Willys with the M2 on a post has no place of its own, because your side's jeep with a gun is the Humvee: a map asks for it with `OwnVehicles.Named("jeepgun")`.

The LMTV has no place of its own either: no army's list has a truck. It brings your squad when it is driven in and is too big for one car (one truck instead of two cars), you can call one from the vehicle spawner (LMTV, among the light vehicles), and a map can ask for `OwnVehicles.Named("lmtv")`.

The Bradley or the M113 (your side) and the BMP-2 or the MT-LB (the enemy's), picked at random each time, take the place of the game's armored carrier (MUDSKIPPER, `Apc`) in the same way, also in convoys, vehicle support and when your squad drives in. More carriers for a side go into the same line of `OwnVehicles.For`: `OneOf(a, b)` picks one of them each time.

The enemy's ZSU-23-4 Shilka stands only where a map asks for it with `OwnVehicles.Named("shilka")`. Mountain Base keeps a place for it south of the helicopter pads, empty until the game has this id.

Your M163 too: `OwnVehicles.Named("m163")`. Mountain Base keeps a place for it just inside the gate of the forward base (map plugin 0.17.17 or later), parked and empty.

On your side the Black Hawk takes the place of the game's transport helicopter and the armed Huey, the Apache, the SuperCobra or the AH-6 Little Bird (any of them) that of its attack helicopter, also when your squad is flown in and when you call one. The enemy's attack helicopter is the Mi-24; its transport helicopter stays the game's.

## What a hit does

All numbers are our choices and meant to be tuned.

- **Side:** front half damage, side normal, back double, roof one and a half. The turret's front turns with it. A direct hit and its own blast count the same.
- **Going through:** a tank's shell reaches 2.6 m into it, a shaped charge 1.5 m, the front costs 1 m of that. The first two things on the way are hit.
- **Tracks:** a hit low on the side, a blast of 150 or more beside it, or a mine. The track stays behind on the ground and the tank stops.
- **Engine:** first hit stops it, second sets it on fire: 80 health a second. Stopped, the crew has it out after 10 s. At the very end of its health nobody can put it out.
- **Main gun:** a hit on barrel or breech silences it; the tank takes only a quarter of a hit on the barrel. It loads for 4 s after every shot, the game's own reload; the 0.2 s in the first log were only its pause between shots.
- **Ammunition:** the lids fly off and it burns upward; no shells any more, the crew lives. With `TurretFlies` it ends the tank instead and throws the turret.
- **Crew:** four men. A dead driver or gunner is replaced after 10 s as long as there are men. With one man left nobody fires. With none everybody in it dies and it stands empty until somebody gets in.
- **The driver's windows:** a rifle bullet breaks one, the next one through it hits him. A .50 goes through at once. While nothing is going on an AI driver looks out of his hatch, and one shot is enough.
- **Commander:** whoever stands at the gun on the roof. He can be shot there.
- **Repairs:** 20 s a part, standing still, 5 s after the last hit, by anybody who sits in it (not only the driver). A mechanic outside halves it, and your squad's mechanic goes to a tank with broken parts though its health is full. Holding the stick doesn't stop a repair: a tank that can't drive stays where it is.

## The T-72

Same rules, three differences, each one shown to Nick in pictures first:

- **Ammunition** lies in a ring low in the hull, under the turret. Hit from the side it ends the tank and throws the turret (`TurretFlies`); the Abrams' crew lives through the same hit.
- **Three men:** no loader. The gunner sits left and the commander right, the other way round from the Abrams.
- **Lower front plate** (below `LowFrontY`) takes normal damage, the rest of the front half. One driver's window in place of three.

The gun on the roof is our DShK; the real one has an NSVT. The model file also holds the armor bricks (`era_hull`, `turret_era`), which Nick left off ("plain as in the big picture"); nothing uses them yet.

## The troop carriers

Made from the game's armored carrier, so they swim, throw smoke and carry a driver and six. Look and weak spots approved by Nick from pictures, the numbers are our choices. The driver has the turret; gunner and commander are not seats but count as the crew of three, like in the tanks.

- **Fast gun:** 25 mm, 30 rounds, 200 a minute; 30 mm, 25 rounds, 240 a minute. Small shells that burst. Against a tank's front and side they do next to nothing (a tenth and a third), but they wear down its tracks, and they come in from behind.
- **Small shells wear things down** (`VehicleShot.Cannon`, also from other vehicles' autocannons): four for a track, the gun or the ammunition, three for the engine, two for fuel or a car's wheel. They go 1 m in and hit one thing.
- **Missile** as the driver's second weapon: the Bradley has two TOW, and its box swings up in 1.6 s before it can fire; the BMP-2 has one on the roof. 12 s to load. It follows the sight. Soldiers use it on armor and go back to the gun while it loads.
- **Engine in front**, beside the driver, the gearbox across the nose.
- **The soldiers in the back** are hit one by one, whoever sits at that place. They live on when the crew is gone.
- **BMP-2** (`ThinSides`): a .50 goes through its sides and back, to a soldier, the engine, or the fuel between the benches and in both rear doors. Its front and turret stop it. Ammunition under the turret ends it, and the turret flies.
- **Bradley:** stops a .50. Its ammunition burns and the gun falls silent, the crew lives.
- The ramp or the doors open for four seconds when somebody in the back gets in or out while it stands.

**The M113 and the MT-LB** (looks approved by Nick, 2 Jan 2027, the plates around the M113's gun included). Driver, gunner and eight men on two benches each. Both have thin sides like the BMP-2, and neither carries shells that could blow it up.

- **M113:** 1,700 health. No gun of its own: the M2 on the roof is the second seat, and its ring turns with it, plates included (`Cupola`). The plates end just under the gunner's line of sight, so he sees over them; they stop a .50 from the front; from behind the man is open. Its fuel is in two armored boxes outside beside the ramp, so it burns away from the men.
- **MT-LB:** 1,500 health. The driver has the small turret with a PKT (250 rounds, 700 a minute), which does nothing to armor. Two big windows: the left one leads to the driver, the right one to the gunner. They stay when the driver looks out (`GlassStays`). Its fuel lies under and beside the men at the back, so a .50 there lights it where they sit.

## The Shilka (enemy, anti-air)

**Status: Implemented, Built, Automated-test verified (rules, model file, sight). Untested in game.** Look approved by Nick, 2 Jan 2027. All numbers are our choices.

- **Guns:** four 23 mm guns fire one after the other, 1,000 rounds a minute, 200 rounds, 8 s to load. The shells are the game's anti-air round, as on our ZU-23-2: they burst within 6 m of an aircraft. They go up to 85 degrees. One seat: the driver is also the gunner, as in all of ours with a gun.
- **Radar:** the game's soldiers see only what is in front of them, a vehicle within 300 m, and a calm guard hesitates. So by themselves they would rarely fire at a helicopter. `OwnTank.Watch` looks twice a second for an aircraft of the other side with somebody in it, all around, within 600 m, at least 6 m over the ground and not behind a hill. It alerts the squad and gives the man at the guns that target. The game drops a target its own search didn't find in the very next frame, and fires only at what that search saw, so `OwnTank.Held` keeps it for up to 1.5 s after the last look and answers both questions (`GetNextTargetOfActor`, `CanSeeActor`). It stays with one aircraft until another is nearer by a third. Flying low or behind a hill keeps you hidden.
- **Breaking the radar:** 12 rifle bullets, three rounds of a .50 or one small shell or rocket on the dish. It then hangs down, nobody is found all around any more, and the shells have to hit. The crew repairs it last, after track, engine and guns. A hit on the dish does little or nothing to the vehicle itself.
- **Weak spots:** thin all around, the turret too (`ThinTurret`): a .50 goes through the sides and the back of hull and turret and through the roof. Engine and fuel lie side by side behind, the belts in both cheeks of the turret. Its front stops a .50.
- **Sight:** a round one of its own with three rings to lead by (`SightStyle.Lead`, an aircraft crossing at 25, 50 and 75 m/s), 2X and 5X. The eye sits on the roof and looks where the guns point.

## The M163 (yours, anti-air)

**Status: Implemented, Built, Automated-test verified (rules, model file, sight). Untested in game. Look approved by Nick, 2 Jan 2027.** Our M113 with floats on its sides and our M167's gun in an open turret. All numbers are our choices.

- **Gun:** the M167's shells and its 1,200 rounds a minute, but 400 rounds; 9 s to load. Six barrels that turn (`VehicleGun.Spin`), with the sound of the M167. Up 80 degrees, down 5, 75 degrees a second.
- **One seat, in the open** (`OpenTurret`): whoever drives also fires and sits in the turret, seen, turning with it. The wall covers him to the shoulders: over it a rifle hits him like anybody else, a .50 or a shell goes through it. Shot there, the next one at the gun needs ten seconds. The driver in the hull is only drawn, as in the other tanks.
- **Sight** (`SightStyle.Open`): no eyepiece, a glass in front of his eye that tips with the gun. Its amber mark leads by itself: the radar says how far an aircraft is and how it moves, and with the mark on the aircraft the barrels point where it will be. The ring of six diamonds fits an aircraft of 14 m and lights up one by one while loading. 1X and 2X. The lead comes from how the aircraft moves and not, as in the real one, from how fast the gun turns: that mark runs away from whoever follows it.
- **Radar:** the dish beside the turret, same rules as the Shilka's (`AntiAirRadar`): a soldier of yours at the gun finds aircraft all around within 600 m. Broken: no lead, no distance, no shells that burst beside an aircraft. Other things are as high as the dish (`RadarBeside`), so only hits on the dish itself count.
- **Weak spots:** as the M113, and its fuel is inside at the left behind; the drum beside the gunner and more rounds behind him in the hull.

## Cars

The Humvee (five people, M2 in a ring with plates) and the UAZ (three people, DShK on a post, no roof). All numbers are our choices.

- **Bullets go through thin metal** and on along their way, so the game itself hits whoever sits there. Each box says what it lets through (`Thin`): a .50 goes through the Humvee's body, a rifle does not; the side windows are open. A rifle goes through the UAZ's doors. The Humvee's plates stop both.
- **Windshield:** two panes of glass. The first round breaks one and flies on.
- **Wheels:** 8 rifle bullets, 2 of a .50, or a rocket, a blast of 100 or more close by, or a mine. The wheel flies off and the car stands on its hub. One of four gone: half the power, and it pulls to that side. Half of them gone: it lies there. The first one put back is the spare.
- A bullet that reaches a wheel from under the car does nothing to it: axles and frame are in the way. So a burst takes one wheel off, not the one across from it too.
- **Engine, in front:** 16 rifle bullets through the grille or 4 of a .50 stop it, as many again light it. A hit there costs half as much health again.
- **Fuel:** 10 rifle bullets or 3 of a .50 light it. The UAZ carries it on both sides under the seats, the Humvee low in the back.
- **Fire** costs 50 health a second; the driver or a mechanic has it out after 10 s standing still, otherwise the car goes up.
- **Under a roof** (`SeatRoom.cs`, all our vehicles with seats under a metal box): the game's soldiers sit about 1.05 m tall over the seat, so whoever would stick out gets smaller while he sits there, never under 80 %. The lab's log says how much; under 85 % lower the seat, or set `Ceiling` where the roof box is thicker than the roof. Put a seat about .1 m under the top of its cushion, if the floor leaves room for his feet. If it doesn't, set `Floor`: whoever sits there stretches his legs forward until his feet stand on it (`SeatLegs.cs`, the MT-LB and the M113).
- **Behind a windshield** (`SeatGuns.cs`, our cars): the game's soldiers sit about .1 m ahead of their seat and the player's eyes .2 m, so put `Seats` about .15 m behind the middle of the cushion, and lower `EyeAhead` where the glass is close: the eyes need .36 m to it (the tests say so), because nothing nearer than .2 m is drawn. Whoever sits beside the driver behind glass holds his gun down between his knees and lifts it only to shoot. A bot there shoots only out at his side or to the back (`PastGlass`), never through the windshield. The log says "gun down" once for each passenger who holds it down; for the rest look at the lab's pictures of seats 0 and 1. Status: Built, Automated-test verified (distances), UNTESTED IN GAME.
- **Weight and springs** (`VehicleSpec.Weight`, `Spread`, `Spring`, `Damping`; `OwnCar.Balance`, every car except the snowmobiles, which have their own): the engine works out the weight from the colliders, and the seats' doors count as solid blocks. The Willys's front wheels were off the ground a fifth of the time, so it galloped. Now the weight lies where every axle carries its share (`Carry`), at most .88 m up and lower on a narrow track, and the springs reach as far as the game's jeep's with twice its damping. A new car needs nothing but right `Axles`, `WheelX`, `WheelR`, `Long`, `Wide`. Status: Built, Automated-test verified (numbers), UNTESTED IN GAME.
- **Hands on the wheel** (`DriverArms.cs`, every car and the snowmobiles): in first person the driver sees the arms of his own soldier, held by the game on the two hand targets of the steering wheel. The wheel is a piece of its own (`steer`, zero in its middle) and turns with them. Give the car `Steering`, `SteerRim` and `SteerTilt`, and run `steermirror.py` last on the model: it cuts the wheel out of the hull and paints the mirrors dark gray. What he sees of it is worked out in `DriverView.cs` (not behind armor): his eyes are .1 m further back than `EyeAhead` says, his hands sit 50 degrees up the rim, and when he gets in he looks just so far down (11 degrees at most) that the upper rim and his wrists are in the picture; he can look anywhere from there. At full lock the wheel turns 30 degrees, not the game's 45, so that no forearm lies across the picture. The tests check it for every car. A sleeve's cuff that stands out past the wrist (TALON and the game's soldiers) is drawn in to the wrist in the copy, because it stuck up as a spike when the hand bent. Status: Built, UNTESTED IN GAME.
- **Top speed** (`TopKmh`, `VehicleSpec.Throttle`, every car but the snowmobiles): the game's jeep has no limit of its own and runs 132 km/h on the flat. Ours have the real ones: Willys 105, Humvee 105, UAZ 100, LMTV 94, Ural 82, Stryker 97, BTR-80 80. Full push up to 85 % of that, so hills cost no more than before; downhill they can go faster. Status: Built, Automated-test verified (numbers), UNTESTED IN GAME.
- **Packs off in the seat** (`SoldierKit.Leans`, for our own soldiers, the job gear on any other skin and the game's radio pack): whoever sits on a chair of one of our vehicles has no pack on his back, because it would go through the backrest. He has it again a moment after he gets out. Status: Built, UNTESTED IN GAME.
- **Glass** (`ClearGlass.cs`, every own vehicle with see-through panes, helicopters included): the game's glass mirrors the sky, which puts a blue veil of about a fifth over the view. While the player looks out in first person, every whole piece named `pane…` or `port` gets our clear glass (about 4 % neutral shade). The splinters of a broken pane get a slightly stronger neutral gray, not the blue. From outside it all stays the game's. Name a new pane that way and it is clear by itself. Status: Built, UNTESTED IN GAME.
- **Under a canopy** (helicopters): slanted or rounded glass has no upright box, so `HeliSpec.Roofs` gives its height over each seat, 2 cm under the glass where the head is. There the height of the helmet is measured on the man himself. If he would get much smaller than 90 %, lower `Seats` into the cushion, which the sill hides; `PilotEye` stays.
- **On its wheels** (`OnItsWheels`, every helicopter on our maps, the game's too): a helicopter's zero is 1.9 m above its wheels. Whoever puts one on the ground lower than that leaves it stuck, so it looks for the ground under its lowest parts when it appears and when a pilot takes the stick, and lifts itself out.
- **No flash inside** (`NoFlashInside`, `HeliSpec.FlashReaches`): the game's `MuzzleFlashManager` has one light without shadows that goes on for a frame at each muzzle. While you look out of one of our helicopters in first person, a shot near enough to light up its inside gives no such light; the flame stays. A rocket fired that near flies without its own light (`NoRocketLightInside`), its flame and smoke stay.
- **One bullet, one man** (helicopters): a rifle's bullet ends in the first man it kills, a .50 goes on. The places (`Zones`) decide whom it gets, not the game's bodies, which are bigger. A pilot is always named: dead if it came through glass, an open door or nothing, with the game's own wound if it came through the skin.
- **The dead in a cockpit** (helicopters): whoever dies in an enclosed seat is put out of sight, because the game would throw his body outside and the other pilot needs the seat. One of your own squad in Spec Ops still lands beside the helicopter, so that he can be revived.
- **People** are the ones really sitting there, nobody is replaced. A rocket or a shell kills who it finds behind the place it hits. Blasts outside don't hurt those inside the Humvee.
- Repairs as in the tanks.

**The Willys jeep** (G-503, plain olive drab as Nick chose, no stars): a rifle goes through all of it, everyone sits in the open, one tank under the driver's seat, 800 health. Two models: windshield up with four people, or folded on the hood with the M2 on a post, the back seat folded and three people (the gunner turns 110 degrees each way). They differ in the gun, the glass and the back seat only (`Willys(gun)` in `VehicleCars.cs`).

**The trucks** (LMTV, olive green, two axles; Ural-4320, green with khaki canvas, three): driver, a passenger and ten on two benches that face each other, no gun, 1,500 health. Look approved by Nick, 2 Jan 2027, with canvas and open beds mixed: every second truck has no canvas (`Cover`). A rifle goes through doors, bed sides, boards and canvas; frame, bed floor, spare wheel and the LMTV's batteries stop it. Engine behind the LMTV's front grille or under the Ural's hood; the LMTV's tank on the right, the Ural's on both sides. A wheel off costs the LMTV half its speed, the Ural a third; with half of them gone it is stuck. A rocket into the side takes one man on the near bench, a tank's shell the one across from him too. Blasts reach everyone. They pull at 75 and 70 % of the game's jeep (`Pull`) and turn at 80 % (`Turning`).

**The rocket truck** (BM-21 Grad on our Ural-4320, the enemy's; two men in the cab, 1,500 health, 75 km/h): meant as something to blow up. Look approved by Nick 2 Jan 2027, plain green. Forty tubes whose rockets go one after the other, left and right from the outside in, and are seen going. An explosion within 2.5 m of the launcher, a rocket or a shell into it or six hits of a .50 set off what is left: with all forty 900 damage over 15 m, less the emptier it is, then up to six bursts in the air above it. However it dies, its rockets go with it. A rifle does nothing to the launcher; cab, engine, wheels and tanks are as weak as the Ural's.
Its crew never fires by itself (every `Effectiveness` is No). A map asks for it: `Grads.Salvo(vehicle, place, rockets, spread)` turns and lifts the launcher, sends real rockets in a high arc that clears the hills (200 to 2,400 m, 42 to 54 degrees, 10 to 24 s on their way) and returns how many will go. Loading all forty again takes its crew 90 s. Nobody gets one from a spawner or a list; it stands only where a map wants `Named("grad")`. Whoever takes it can fire it from the right seat, never lower than 14 degrees over its own cab.

## The eight-wheelers: Stryker and BTR-80

Looks approved by Nick from pictures, 2 Jan 2027. The numbers are our choices. They are cars (made from the game's jeep with a gun), share the place of the armored carrier with the tracked ones, and a side gets any of its own.

- **Stryker** (M1126): driver, a gunner inside under a remote M2, nine on two benches, out over the ramp. Its armor stops a .50 all around. What a .50 can hit: the wheels, the fuel in the boxes outside beside the ramp (burns, men live on), and whoever sits in the back while the ramp is down. 2,200 health.
- **BTR-80**: driver, gunner in the turret with the 14.5 mm, eight more, out through a door in each side. Its front stops a .50; sides, back, roof and turret don't, and behind them lie the men, the engine in the back and the fuel beside it. The driver can be sniped through his windshield (first round breaks the pane). 1,700 health.
- **Wheels:** 16 rifle bullets or 4 of a .50, half the wheels off and it lies there. The second axle steers too.
- **Rockets and shells** kill whoever they find behind the place they hit.
- **A shared door:** pointing at a door whose seat is taken gets you the next free one behind it. Also for the tracked carriers.
- Nobody inside can shoot out. The BTR-80 cannot swim here.

## Snowmobiles: TITAN and A-1

The Polaris Military 850 TITAN 155 (your side, white) and the Russian A-1 (the enemy, gray camouflage on the hood), for the Arctic radar map. Numbers and rules in `VehicleSleds.cs`, the vehicles in `OwnSleds.cs`. Shapes measured from photos; all numbers of damage and speed are our choices. First run in 0.85.20.622: they drive, turn, break and get repaired. How they sit, the driver's view and the crawl came after it: Built, Automated-test verified (numbers), UNTESTED IN GAME.

- **Where:** only on a snow map. The map's plugin calls `OwnVehicles.SetSnowmobiles(sceneName, true)` once (public static, by reflection); then the game's quad (PROWLER, slot `Quad`) becomes the TITAN on your side and the A-1 on the enemy's, and the vehicle spawner lists the TITAN. On any of our maps `OwnVehicles.Named("titan")` or `("a1")` gives one.
- **Built on the quad:** its four springs, engine sound, driving and both seats. The front springs stand under the bolts of the skis, which steer; the rear two under the track. They count as a car with one axle: the skis are its two wheels, `TrackL` is the one track.
- **Two seats:** the driver at the handlebar, the passenger looks ahead and uses his own gun. While you ride behind, your seat moves a little to the right so that the driver's helmet isn't all you see. Both sit in the open: the bodies stop no rifle.
- **How they sit** (`RiderModel.cs`, `Riders.cs`): the game's pose hangs the driver over the handlebar. He leans only as far as his arms need now; the passenger sits upright and his gun goes with him. No pack on the driver.
- **The driver's own view:** eyes lower and further back than the game's (`Eyes`), looking 11 degrees down at first, so that handlebar, hands and windshield are in the picture. Only your arms are drawn in first person, so a camera outside films two arms without a body; in third person the whole soldier is there. While you drive in first person, whoever rides behind sits a little back and to the right.
- **Skis:** 6 rifle bullets each. One off: it turns half as well, pulls to that side and loses 15 % of its power. Both off: it hardly turns. If it gets stuck with a ski off, its own track pushes it on at a crawl (`VehicleState.Crawls`).
- **Track:** 12 rifle bullets on the TITAN, 14 on the A-1. It comes off, lies in the snow behind, and the snowmobile stops until it is repaired.
- **Engine, under the hood:** 10 bullets stop it, 10 more light it. **Fuel, in front of the driver:** 8 bullets light it; from the side a leg is usually in front of it. Windshield: breaks, stops nothing.
- A blast close by takes a ski or the track, whichever is nearer. Repairs 20 s a part, as on the cars.
- Health 600 and 700; they pull at 90 and 65 % of the quad (the quad's limit would be about 144 km/h on flat ground, worked out from its drag, not measured).

## Motorcycles: the dirt bike

The Christini AWD 450 Military Edition in olive green, your side's. Looks, controls and plan approved by Nick from pictures, 2 Jan 2027 ("Looks amazing"). Status: Built, Automated-test verified (rules and numbers), UNTESTED IN GAME. All numbers are our choices. The rules of riding are in `RidingModel.cs`, sticks, keys and camera in `Riding.cs`, numbers and parts in `VehicleBikes.cs`, the vehicle in `OwnBikes.cs`.

- **Where:** it takes the quad's place on your side on our maps without snow, also in the vehicle spawner. `OwnVehicles.Named("dirtbike")` gives one on any of our maps. The enemy gets none of this kind.
- **Controls:** left stick steers, right stick leans and moves your weight back and ahead, RT gas, LT brakes and then goes backward, A slides the rear wheel, RB held looks around, X held gets off. Aiming and firing do nothing while you ride. Keyboard: W, A, S, D as in any car and it leans by itself; Q and E lean further, Shift and Ctrl move your weight back and ahead, Space slides, the mouse looks around.
- **The lean:** steering alone gives a little over half of a turn, the lean the rest. Leaned as far as the turn needs, it holds best. Weight back with full gas lifts the front wheel. In the air the right stick turns the whole bike.
- **Riding help** (setting `Vehicles.RidingHelp`): On leans half as far as needed by itself, and you fall only from real mistakes (hitting something hard, landing on your side). Full leans by itself and never falls. Off leaves all of it to you.
- **A fall** throws off everybody on it and costs up to 40 health, never the last. The bike lies there until somebody gets on, which stands it up.
- **Underneath** it is the game's quad, whose body stays upright on four springs close together; only what one sees and what shots meet leans (`Reloaded body`). So soldiers drive it as they drive a car, and lean as the turn asks. They fall only when a wheel is shot off.
- **Damage:** health 450. Five rifle bullets take a wheel, and without one it doesn't drive until it is repaired (20 s). Engine 8 bullets, tank 7. The bodies stop no rifle.
- **Another motorcycle:** a `VehicleSpec` with `Bike` filled in, pieces `hull`, `grilles`, `grilles_burnt`, `bars` (fork and handlebar, already tilted, zero at `Bars`), `wheelF`, `wheelR`, `hubF`, `hubR`, `far_hull`. **With a sidecar:** `Side` -1 (left) or +1 (right), `SideX`, a third place in `At`, pieces `wheelS`, `hubS` and `FarSide`. It then neither leans nor falls, for you or for soldiers, and drives with the normal car controls. Its zones and boxes need `Wheel2` and `wheel box2`.
- **The enemy's: a Ural Gear-Up with a sidecar** (`VehicleUralMoto.cs`, look approved by Nick, 2 Jan 2027: "Yes, in camouflage"). Sidecar on the right with the PKM (`MountSpec.Pku`, 35 degrees each way, because its stock is at his shoulder), a driver, the gunner and room for a third man behind the driver. Health 700, six rifle bullets a wheel, engine 10, tank 8, 95 km/h; the numbers are our choices.
  Without the front or rear wheel it stays where it is, without the sidecar's it drags itself on. On our maps the enemy's armed jeep is the UAZ or this one, so patrols, convoys and support calls bring it, and the hunters of Spec Ops ride two of them (`So04Encounters.Riders`). Model: `expuralmoto.py` and `exppku.py` (project files, docs/vehicles/source/uralmoto), then `fixsno.py` and `fixfaces.py`. `OwnVehicles.Named("uralmoto")`, `GUNLAB=vehicle-uralmoto`. Status: Built, Automated-test verified (rules and numbers), UNTESTED IN GAME.
- **The man in a sidecar:** set `RoofGunMount`, `RoofGun`, `Ring` (the gun's axis), `RoofGunner` (his seat), `Aside`, and `Bike.GunnerFeet`. He sits, and takes his gun's turn along in seat and back (`Follows`, `Twists`, `Sways`). A gun held by stock and pistol grip gives his wrists in `MountSpec.Hands`. `tests/BikeTests.cs` checks that both hands stay on it as far as it turns.
- **Parts** (vehicle workbench, `dirtbike_kit.bin`, written by `expdb.py <file> kit`; built and rules tested, UNTESTED IN GAME): sidecar with an M240B and its gunner (50 degrees each way, 90 km/h) or with a stretcher that heals the squad while it stands; a rack with ammunition in the passenger's place; a quiet exhaust (in Spec Ops, enemies who don't know about you notice you from half as far, `SquadStealth`); hand guards and crash bars (half the damage in a fall); tool bags (first wheel back in 8 s); an AT4 that the first soldier with a spent rocket takes; four paints.
- **Test:** `GUNLAB=vehicle-dirtbike` rides it with both sticks first, then shoots at every part. `GUNLAB='kit-dirtbike:sidecar=gun;rack=ammo;front=guard'` tries the sidecar.

## On four tracks: the Sno-Cat

The Tucker Sno-Cat 1600 the Marines train with in the mountains (your side, winter white), an M2 in a ring on the roof. Look approved by Nick from pictures, 2 Jan 2027. Numbers and rules in `VehicleSnocat.cs`, the tracks in `OwnTracked.cs`, everything else as on the cars. Never run in the game yet; all numbers of damage and speed are our choices.

- **Where:** only on a snow map (`SetSnowmobiles`), where the game's jeep with a gun becomes the Humvee or the Sno-Cat on your side. `OwnVehicles.Named("snocat")` gives one anywhere on our maps.
- **Seven people:** driver, passenger, four in the back, and the gunner, who stands in the ring. The cab is thin sheet and glass and stops no bullet.
- **Tracks:** 16 rifle bullets each, 4 of a .50, one rocket; 20 s to put one back on. One off: half the speed, 70 % of the steering, and it pulls to that side; the belt stays where it came off. Two off: stuck.
- **Engine, behind the cab; fuel, in the right deck box.** Health 1,400, about 45 km/h.
- **Another vehicle on separate tracks:** set `Tracks` (a place for each, left ones from front to rear, then the right ones, two for each of the `Axles`), `TrackLong`, `TrackW`, `PivotY`, `Pitch`, `SprocketR`, `TrackTurn` (0 = its axles don't steer) and `Rocks`. Each counts as a wheel everywhere (`Wheel0`..., boxes `wheel box0` and `wheel top0`..., springs of the game's jeep). Pieces: `axle<n>`, `pod`, `sprocket`, `track0` to `track5`, `tracklaid`. `OwnVehicles.Carries` is the one place that decides what an axle hangs on.
- **Colors** in the vehicle workbench: winter white, snow camouflage, olive, woodland, rescue orange, gray. It has no other parts yet, so the workbench opens on its paint (`VehicleKit.OnlyPaint`) and its kit has no file. A paint is a line in `GunKit.VehicleShades`; it colors what the model calls `hullc`, `hull2`, `hull3`, `tarp`.
## In two parts: the Vityaz

The DT-10PM Vityaz, the enemy's snow carrier in winter camouflage: a front part with cab and engine and a rear part for the squad, on a joint. Look approved by Nick from pictures, 2 Jan 2027. Numbers in `VehicleVityaz.cs`, the joint in `VehicleJoint.cs` (tests: `tests/VehicleJointTests.cs`), the vehicle in `OwnTwoPart.cs`. Never run in the game yet; all numbers of damage and speed are our choices.

- **Where:** only on a snow map (`SetSnowmobiles`), where the enemy's jeep without a gun becomes the Ural or the Vityaz. `OwnVehicles.Named("vityaz")` gives one anywhere on our maps. It is 13.6 m long and its tightest circle has a radius of about 10 m at the front part's middle: a place to stand needs 11 m behind the spot, a road wide curves.
- **Thirteen people:** driver, passenger, a gunner at the PKB in the roof's ring (all around), ten on the rear part's benches. They get in and out at its rear door. Sheet metal, canvas and glass stop no bullet.
- **Four tracks**, two on each part: as on the Sno-Cat, 16 rifle bullets each, one off = half the speed and it pulls to that side, two off = stuck.
- **Engine, behind the cab; fuel, behind the engine.** Health 1,800, about 45 km/h.
- **The joint:** only the front part has physics, with the game's four springs under it. The rear part is placed every frame: ahead its tracks follow the joint like a trailer's, going back the steering rams bend it as the curve asks (at most 25 degrees a second), and it tips and leans with the ground under its own tracks. At most 36 degrees to the side, 28 up or down. Its boxes belong to the front part's body, so it stops at walls and is hit like the rest.
- **One space for both parts:** all numbers are measured in the vehicle stretched out straight. What is behind `JointZ` belongs to the rear part: seats, boxes, zones, door, tracks. No box or zone may lie across it. A hit is looked up in both parts' spaces (`Meet`, `BlastTakes`).
- **Another one in two parts:** set `JointZ`, `JointY`, `RearZ`, `RearFeet`, `WholeLong`, `Rollers`, `Drums`, `DrumY`, `RearPitch`, `RamFront`, `RamRear` beside the Sno-Cat's `Tracks`; the `Axles` are the springs under the front part. Pieces: see the head of `OwnTwoPart.cs`.
- **Test:** `GUNLAB=vehicle-vityaz` also drives a circle, straight on, back, and back in a curve, and writes how far it bends each second.


## Helicopters: Black Hawk and Huey

Shapes approved by Nick from pictures, 2 Jan 2027. The numbers are our choices. The space's zero is on the ground under the rotor's mast, the game's zero 1.9 m above it.

- **Skin** stops no bullet: it goes on and ends in what is on its way. Every part inside is also a box of its own (`VehicleSpec.Met`), so a bullet through an open door finds the gearbox too. One bullet breaks or kills one thing. A bullet hurts the whole helicopter only as the game has it (rifles hardly).
- **Pilots** sit behind glass: one rifle bullet through the windshield kills. 0.6 s later the copilot flies on; with nobody left it falls. Door gunners and passengers sit in the open.
- **Engines:** 16 rifle bullets or 4 of a .50, a rocket at once. The Black Hawk flies on one of two with half the lift. Without any it glides down at about 9 m/s, slower while you pull up (5), and pulling up in the last 14 m softens the landing once. A hit on a dead engine lights it.
- **Main rotor** (40 points, mast and gearbox): it falls. **Tail rotor** (20, also its shaft in the boom): it spins, less at speed.
- **Fuel:** 10 rifle bullets (Black Hawk 20) and it burns: 90 health a second.
- **Repairs** and putting out a fire only on the ground.
- Black Hawk: 2,500 health, two miniguns, the pilot fires nothing. Huey: 1,900 health, 24 rockets and two fixed miniguns for the pilot, an M240 on each side.
- The Black Hawk has twelve seats: two pilots, two gunners, eight on the two benches. It also flies your squad in and comes for the extraction at the end of Spec Ops (`Pickup.cs`, single player). That one waits for every living squadmate and a rescued pilot who is with you; after 45 s whoever is missing is put in his seat. Crew stays at home where the seats are needed, which also helps when the game's own helicopter comes.

## Attack helicopters: Apache and SuperCobra

AH-64D and AH-1W, shapes and all four cockpits approved by Nick from pictures, 2 Jan 2027. The numbers are our choices. Damage as above, and:

- Two men, one behind the other: the pilot behind with 24 rockets, the gunner in front. The **gunner flies on** when the pilot is hit. You get in from either side; the pilot gets out to the right, the gunner to the left.
- Both fly on one of two engines. **Ammunition** under the cabin: 16 rifle bullets, 4 of a .50, and it burns.
- **Nose gun:** 30 mm with 60 rounds (Apache, 86 degrees to each side), 20 mm with 75 (SuperCobra, 110). Small shells that burst. It points where the gunner looks. He looks out of the cockpit with a crosshair; while he aims, through the sight in the nose, which has its steps of zoom.
- **Eight Hellfires**, the hit of a TOW. They fly to the point in the gunner's sight until they arrive, up to 1.2 km, and leave only within 45 degrees of the nose, so he can't look further aside while they are chosen. All eight are loaded again in 25 s. Soldiers use them on what has armor. On the rack you see how many are left.
- Apache: 2,400 health, its main rotor stands 50 points. SuperCobra: 2,000, and it turns faster.

## Mi-24 and AH-6 Little Bird

- Mi-24: 2,800 health, two engines, pilot and gunner one behind the other, each behind his own glass. The pilot has four rocket pods; the gunner takes the stick when the pilot is hit. Its panes are bulged, so each is a whole box instead of a tilted plate. No seats in the cabin. The gunner has the four-barreled 12.7 mm nose gun (60 degrees to each side, small bursting shells so that it works like the others) and four guided missiles in tubes, which stay on the wings after firing.
- Little Bird: 1,200 health, one engine, two fixed miniguns and two pods for the pilot, a copilot beside him, no doors. Boxes named `open...` let a bullet through to the pilots as a window does, with no glass to break (`VehicleSpec.IsOpen`).

## On screen

The drawing stands beside the vehicle panel, front up, with the turret as it is turned. Yellow is broken and can be mended or a new man on his way, red is lost. It follows the vehicle panel's settings (shown, size). The places of crew, engine and ammunition come from the zones. A car shows its wheels, its fuel and a dot for every seat, dark when somebody sits there. Breaking something, or having it broken, also gives a short message.

## Patrol boat: BL-680

The Russian BL-680 (the enemy, 6.8 m, dark gray collar) with a PKB on a post in the bow. Numbers and rules in `VehicleBoats.cs`, the vehicle in `OwnBoats.cs`. Shape measured from photos; all numbers of damage are our choices. Never run in the game yet.

- **Where:** in place of the game's small boat (MARLIN, slot `Rhib`) on the enemy's side, so at Mountain Base's lake dock, where the two boats are one of your ways out. No map change is needed. Your own side has the SOC-R. `OwnVehicles.Named("bl680")` gives one anywhere on our maps.
- **Built on the game's boat:** its floating, driving and engine sound. The gun's seat is a copy from the game's jeep.
- **Eight people:** the driver behind the windshield, one beside him, five along the two sides of the engine cover, looking out, who use their own guns, and the gunner in the bow. All in the open: the collar stops no rifle.
- **Collar:** five chambers, 8 rifle bullets each. A flat one costs 14 % of the speed and 10 % of the steering, and that corner sits lower. With all five flat it still crawls on, because the hull floats by itself. Uneven ones pull to their side.
- **Engine, under the cover at the back:** hit from behind or through the collar. **Tank, low in the middle.** Fire, repairs and messages as on the cars ("Collar flat").
- Health 900. About 46 km/h, the real one's 25 knots. At full speed the bow comes up about 2 degrees (worked out in `floatsim.py`, not measured in the game).

## River boat: SOC-R

The fast aluminum boat of the US Navy's river crews (your side, 10 m, woodland camouflage), with five guns. Numbers and rules in `VehicleSocr.cs`, the vehicle in `OwnBoats.cs`. Shape from photos and published measures; all numbers of damage are our choices. Never run in the game yet.

- **Where:** in place of the game's small boat (slot `Rhib`) on your side, and at Mountain Base's lake shore below the landing zone (map 0.17.19 asks for `OwnVehicles.Named("socr")`). Nobody at the helm: it is held against drifting.
- **Eleven people:** the helmsman, two miniguns in the bow, two M240s amidships, one beside the helmsman, two on the bench before the engines, two at the foredeck, and the M2 in the stern, which looks back. The gunner of the M2 is seat 1 in the game, the side guns 2 to 5. The side gunners stand, turn with their gun and aim through an open ring sight over the shield. The seats at the foredeck get out over the bow.
- **`SideGuns`:** guns beside the first one, each a `HeliGun` with a `Mount` piece that only turns. They are copies of the game's transport helicopter's door gun. `RoofTurn = 180` turns the usual roof gun to face the stern; its places and boxes are still given as if it looked ahead.
- **`Jets`:** its two "chambers" are waterjets under the platform at the stern, 24 rifle bullets each. One broken halves the speed and pulls to its side; with both broken it lies there. The hull itself floats whatever happens.
- **Armor** round the engines, at the helm and on the guns stops a rifle, not a .50. The rest is thin aluminum.
- Health 1,800. About 74 km/h, the real one's 40 knots, bow 1.7 degrees up (worked out in `floatsocr.py`, not measured in the game). `PlaneFront` to `PlaneFromRear` say where and how hard the water lifts it.

## Pictures, icons and names in lists
- `assets/art/vehicles/<id>.png`, 768 x 512 on nothing, all from the same side and in the same light: `tools/pictures/make.sh <id>` renders it from the model, with every part where the game puts it. The test run fails for a vehicle without one.
- `VehicleLooks.cs`: which of ours a side gets for one of the game's kinds, its icon (Bradley and BMP-2 as infantry fighting vehicles, LMTV and Ural as trucks) and its shape on the map. The vehicle decides, not the spawner it came from.
- The vehicle spawner in a match on our maps lists ours in place of the game's they stand in for, so what you pick is what comes. Armies and the drops keep the game's entry, because they are saved with it; the drop wheel names what arrives.
- The pause menu makes the spawner's prefabs one at a time while it is open (`OwnVehicles.Warm`), because the first opening took 461 ms with 0.85.20.601.
- The menus have no map yet, so the team editor and the list for the drops show what comes on our maps (`VehicleCatalog.Ours`, by side; more than one = "M2 BRADLEY + 2 more", the details name them all) and say what the game's maps have. Only the look: the army and its file still hold the game's vehicle.
- Seen in the game with 0.85.20.601: the spawner's list and pictures. To check since then: the team editor's vehicles for both sides and after switching sides, the drops' list, the time of the line "vehicle spawner" in the log after a second in the pause menu, and that the pause menu itself moves smoothly.

## Parts you choose: the vehicle workbench

Nick, 2 Jan 2027: a vehicle edit screen like the weapon edit screen, the Humvee and the LMTV first, then the dirt bike. Status: built, rules tested, not seen in the game yet.

- **Ways in:** pause menu > YOUR VEHICLES, the squad page (View or V), and `VehicleListScreen.Show(tabs, tabTo)` for the armory in the main menu. The screens need no match.
- **Files:** `VehicleKitModel.cs` (places, parts, numbers, what goes with what, the list; no Unity), `OwnVehicleKits.cs` (the parts on the real vehicle and what they do, and the figure for the screens), `VehicleListScreen.cs`, `VehicleBenchScreen.cs` (with `VehicleStage`), `tests/VehicleKitTests.cs`.
- **A build** is text: `humvee:roof=tow;cover=open` names only what differs from standard. `VehicleBuild.Spec` turns it into a `VehicleSpec` of its own; prefabs are kept by `Key`. Yours are in the config, section Vehicles, saved ones in `RavenfieldReloaded.vehicle-builds.txt`.
- **It counts** for every vehicle of that kind on your side, from the next one that appears, in single player. If a build can't be put together, the standard one comes and the log says why.
- **Pieces** are in `assets/weapons/humvee_kit.bin` and `lmtv_kit.bin` (`expkitv.py`, then `fixcar.py`); a piece of the kit is named with a `+` in the spec.
- **Another vehicle:** its kit file, its `VehicleKit` with places and parts, its branch in `VehicleSpec.Built`, its views in `VehicleStage.Aim`. The list picks it up by itself.
- **Lab:** `GUNLAB=screens-vehicles` takes the screens from the main menu at three window shapes, `GUNLAB='kit-humvee:roof=tow;cover=open'` tries one build: every place, its guns, a drive, a full crew.

## A new tank

1. Model: same space (metres, x right, y up from the ground, z forward, zero in the middle of the hull). Pieces: `hull`, `grilles`, `grilles_burnt`, `hatch` (zero on its pivot), `head`, `glass0`... with the broken `glass0x`..., `skirtL0`..., `wheel`, `idler`, `sprocket` (zero in the hub), `track0` to `track5` (one link's way in six steps), `tracklaid`, `turret` (its height from the ground, x and z from the ring), `mantlet`, `barrel` (from the trunnion), `far_hull`, `far_turret`, `far_barrel`. If there are any: `panel0`, `panel1`, `hole`, `ringhole` (hull space, shown once the turret is gone).
2. Under 32,000 triangles near and 3,000 far, as the file counts them after `fixfaces.py`.
3. A `VehicleSpec` beside `Abrams`, and into `All`: measures, `Zones` (what is inside), `Boxes` (what shots and the world meet), `Windows`, `Crew`, `RoofGunMount` (an id of `MountSpec`), `LowFrontY` and `LowFrontZ` for a weak lower front, `TurretFlies`.
4. Its side and kind in `OwnVehicles.For`. Look up which prefab the game gives that side: only the RHINO and the MUDSKIPPER are known to us.
5. `./tests/run.sh` tells what is missing. Then `GUNLAB=vehicle-<Id>`.

## A new troop carrier, or a small turret on something else

- On tracks: a tank's list above, `Carrier = true`, `Seats` and `SeatTurn` (driver first), `Push` and `TurnPush`, `Rear` with the pieces `rear0`, `rear1`. `MainGun = null` with a `RoofGunMount` makes one with only a gun on the roof (the gunner is then the second seat).
- `MainGun`: with a `Blast` it fires small shells, without one plain bullets (`Shots`, `Hard` for a heavy machine gun). `Missile = null` for none. Pieces of a turret: `turret`, `mantlet`, `barrel`, `far_turret`, `far_barrel`, and `launcher`, `far_launcher` (zero on `Missile.At`).
- On a car: `OwnVehicles.SmallTurret(spec, vehicle, seat, at, near, far)` copies the turret over from the game's carrier. Uses `Ring`, `Trunnion`, `MuzzleZ`, `Sight`, `Up`, `Down`, `TurnSpeed`, `Aside`. The turret is a copy of only a part of the carrier, so anything on it that points at the rest (its camera's seat, its display) has to be pointed at ours or taken off (`Bring`). The log line `[Sights] camera draws: ... -> good` says that a gunner's camera works; a bad one is switched off before it can crash the game. The BTR-80 has such a turret: `DressCar` does it for every car with a `MainGun`, and its gunner is a seat of his own that turns with it.
- Anti-air: `MainGun.Fuse` (metres from an aircraft at which the shells burst), `Muzzles` (from the trunnion, fired in turn), `Ends` (how far they fly), and `Radar = true` with `RadarAt`, a zone `VehiclePart.Radar` and the pieces `radar`, `far_radar` (zero on the axis the dish tips about) and `arms` (on the turret).

- `DriverEye`: with `MainGun = null`, where the driver looks out. He can look around from there and has an outside view too.
- `Cupola = true`: the roof gun's ring is a piece `turret` (and `far_turret`), zero at `Ring`; boxes on `Turret` turn with it. `HatchOpens` says how the driver's hatch swings. `GlassStays`: the windows are not in that hatch. `DriverWindows`: the first so many windows are the driver's, the others the gunner's.

## A new car

1. Model: same space, zero midway between front and rear axle (any place will do for more than two, `Axles` has the numbers). Pieces: `hull` (doors, seats and steering wheel in it), `grilles`, `grilles_burnt`, `glass0`, `glass1` (left, right; the trucks have three: front, left, right) and broken `glass0x`, `glass1x`, `wheelL`, `wheelR`, `hubL`, `hubR` (zero in the hub, outer side away from the car), `far_hull` with the wheels in it. If there are any: `turret` (turns with the gun: y from the ground, x and z from `Ring`), `port` (glass in it), `far_turret`, `spare`, `cover` and `far_cover` (canvas, with `Cover = true`; its boxes are called `cover ...`), and others by name in `Extras`. Under 20,000 triangles near, 1,000 far.
2. A `VehicleSpec` with `Car = true` in `VehicleCars.cs`, and into `All`. `Axles` front to rear (two to four), `Steered` how many of them steer, `Seats` driver first and without the gunner, `SeatTurn` for benches, `Carry` for axles that don't stand evenly around the middle (what part of the weight each has; without it the car leans), `Cabin` for people behind armor, `RoofGunMount = null` for a car without a gun (it is made from the game's plain jeep). `Tubes` makes its turret a rocket launcher (pieces `rocket`, one in its tube, and `round`, one in flight, in place of `barrel`; it then lives as `OwnGrad`), `Below` keeps the gunner in the cab.
   A gunner goes round `Ring` with his gun and stands .76 m behind it. So on a post the gun sits on an arm .25 m in front (`gunarm.py`, the piece `turret`), and he stays over the floor at every angle (`GunnerAt`; until 0.85.20.579 he swung out beside the UAZ).
3. Wheels are numbered left from front to rear, then right. Boxes need these names: `wheel box0`..., `glass0`..., `engine box` (`Pass`, and only the glass thin). `binlookcar.py <car> box` draws them over the model.
4. Its side and kind in `OwnVehicles.For`, and the game's vehicle it replaces in `KindOf`.
5. `./tests/run.sh`, then `GUNLAB=vehicle-<Id>` (the list of cars is in `GunLab.cs`).

More for a car behind armor (all in `VehicleApcs.cs`): `Doors` (which seats each serves, the box to point at, where they get out), `Below` (the gunner sits in the hull under a roof gun and looks through `Sight`, which moves with the gun and lies beside its muzzle so that the barrel stays out of the picture), `Plates` (stopped rounds do nothing, nobody inside shoots out), `StopsHeavy` (a .50 stops at the first thing it meets), `Tires` (rifle bullets a wheel takes), `Mass` and `Steady` (against tipping over), `Rear` and `RearOpens` with the piece `rear0` for a ramp. The driver looks out through the front, which isn't drawn from behind: his eye is .85 m over and .2 m before his seat, and the undersides of hatches and louvres there have to come off the model. What hangs over him goes into the piece `periscopes` (in `Extras`), which is hidden in his own view. The roof over a seat must be a thin box, not the top of a solid block, or `SeatRoom` makes him small. A new `Seats` line needs a door for everyone, and the tests check it.

A car without a gun is used by the Willys. More than two axles (Ural), more seats than the jeep's four and turned seats (both trucks) have never run in the game.

## A new boat

1. Model: y = 0 is the keel, z = 0 the middle. Pieces: `hull`, `grilles`, `grilles_burnt`, `glass0` and broken `glass0x`, `steer` (zero in the hub), one `tube0`... and flat `tube0x`... for each chamber (left front to rear, right front to rear, bow), `far_hull`, and `turret` under a gun.
2. A `VehicleSpec` with `Car = true` and `Chambers` in `VehicleBoats.cs`, and into `All`. No `Axles`. `ChamberAt`, `ChamberSize`, `Waterline` (water over the keel at rest), `FloatX` and `FloatZ` (where the four floats are). The chambers are `Wheel0`... in the rules; their boxes are `wheel box0`....
3. Its side and kind in `OwnVehicles.For`; the game's other boat (slot `AttackBoat`) has never been tried.
4. `./tests/run.sh`, then `GUNLAB=vehicle-<Id>` on a map with a lake.

## A new helicopter

1. Model: `GLASS` (names of the panes in order) and `AIMED` (guns that turn) in its file. Pieces: `hull` (doors, mast, stabilizer, wheels, pods, fixed guns), `glass0`... and broken `glass0x`..., `rotorhead`, `blades` (zero in the hub, turn about y), `tailhead`, `tailblades` (zero in the hub, turn about x), `gunL`, `gunR` (zero on the axis they tip about, bore along z), `far_hull`. Under 32,000 triangles near and 3,000 far after `fixcar.py`.
2. A `VehicleSpec` with `Heli` in `VehicleHelis.cs`, and into `All`. `Crew` in the order of the game's seats (at most eight; the second and third are its door guns, without a line in `DoorGuns` they become plain seats). `SecondPilot` flies on when the pilot is dead. Boxes for panes are called `glass0`....
3. Its side and kind in `OwnVehicles.For`. `./tests/run.sh`, then `GUNLAB=vehicle-<Id>`.
4. `Gear` also decides what its front and rear pair weigh (`FrontWeight`): both hang on the body as weights, and with the game's own 50 and 10 kg the Huey, the SuperCobra, the Mi-24 and the Little Bird fell on their noses in flight (.553). A test flies each one in sums.

A detailed cockpit: `Inside = "<file>"` in `HeliSpec`, a second file with one piece, `inside`, with 28 colors of its own and under 37,000 triangles (`HeliSpec.InsideMost`; its points must stay under 65,536). It is on only while the player sits in there and looks out in first person. The plain cockpit is then a piece of its own in the helicopter's file, `cabin`: everybody else sees that one. Panes stay `glass` pieces, in `inside` they would not be clear. Without `Inside` nothing changes.

Fans in the cockpit: `Fans` (middle of the blades, turned right and down) and the piece `fan` (zero in its middle, axis along z, motor and arm belong to the hull). They turn with the engine.

A camera that leads missiles, without a gun (Little Bird): a `HeliNose` without `Gun`, with `Who` (the seat) and, if there is a screen in the cockpit, `Screen` (its corners from the lower left round to the upper left). The screen shows the live picture while the player sits there and looks at his cockpit (`CameraScreen`, 400 x 300, every fourth frame, no shadows); aiming shows it full size in the seat's `SightStyle`. Pieces: `sightN` and `missile`, no `gunN`.

With a gun under the nose: `NoseGun` (and `Missiles`), `Attack = true`, its gunner is `VehiclePart.Gunner` and has no door gun; if he flies on, `SecondPilot = VehiclePart.Gunner`. Pieces: `gunN` (zero on the axis it tips about, barrel along z); if there are any `gunT` (only turns, zero in `Turns`), `sightN` (the ball with the sight, zero in `Sight`) and `missile` (zero in its middle, hangs at every place in `Missiles.At` until it is fired). `Ahead` puts the sight's camera clear of the model: check it at the far end of `Aside` too. Seats within 0.15 m of the middle count as one behind the other. The sight's look is a line in `SightStyle` with the same `Id`.

## The planes that fly past

The An-26 (the enemy's paratroopers, `So06Support`) and the A-10 (your laser-guided strike, `FireSupport`) are not vehicles: `OwnPlanes.Dress` changes the looks of a fresh copy of the game's Skirmish plane, which flies, sounds and removes itself. Only on our own maps; if anything is missing the game's plane flies. A new one is a line in `PlaneModel.cs` and a file with the piece `hull` (zero on the ground it would stand on) and, with propellers, `prop` (zero in the hub, turns about z); at most two propellers, they take over the game's. Look at it with `GUNLAB=plane-an26` or `plane-a10`. Your own flight in by parachute keeps the game's plane; our maps have none.

## Not there yet

- A tank's wheels do not move on their springs; the hull does.
- A light car without a gun for the enemy: his is the Ural.
- Co-op: needs the breaking sent to the others, so it keeps the game's tank.

## To check in the game

- It stands on its tracks (the lab says 0.96 m), drives, turns on the spot, does not hang on its boxes.
- Both places: what you see from them, the sight, the M2 and the man's hands on it.
- Links run the right way, and the far version takes over without a jump.
- Every part in the lab's list, the messages, the drawing and its line, the repaired track.
- The lid of the driver's hatch and his head, the lying track on a slope, the wreck.
- The troop carriers: they stand level on six springs, turn on the spot, swim; the fast gun's sound keeps its pace; the launcher swings up beside the turret and the missile leaves it cleanly; six soldiers sit on their benches and get out behind it; soldiers use the missile on tanks; the thrown turret of the BMP-2; you can change to the missile and back with the controller.
- The M113: the man at the M2 stands in the turning ring and his plates turn with him, driving without a gun, the ramp reaches the ground. The MT-LB: what the driver sees over the PKT, its sound (a loop of the tank's machine gun), the turret right of the middle. Both: eight men on the benches inside the walls, and the lab's .50 through the side hits the man, the fuel and the engine.
- The Shilka: the lab's four hunts (helicopter in front, behind, too far, radar broken); the dish leans with the guns and hangs when broken; four muzzle flashes in the right places; the eye on the roof doesn't look through the dish or the turret when the guns are raised; frame time while it fires; whether it is too deadly for a helicopter at 300 m.
- The M163: the lab follows a helicopter that flies across with the mark on it (most shells should burst there), then the hunts as the Shilka's, with an enemy helicopter; the man in the open turret: hands on the grips, feet not through the floor, head over the wall, his body not in his own view; getting out beside the hull with the turret turned; barrels turn and stop; whether he dies too easily.
- Frame time with three of them in sight.
- Cars: they stand on their wheels (the lab says 0.73 m), steer, don't tip over; hands on the steering wheel; nobody sticks through roof, doors or the steering wheel; the gunner's feet on the deck, his view over the gun and through the thick glass; clear glass from inside; a missing wheel sinks that corner; the soldiers drive on with three wheels.
- The Willys: its wheels stand 1.25 m apart and the game's 1.9 m, so watch whether it leans or tips over in turns (the lab says how far); four people in the plain one, the two in the back with their knees clear of the front seats; the M2 clears the folded windshield.
- The LMTV in the vehicle spawner's list: its picture, the space it needs, where it lands.
- The trucks: twelve seats (the lab enters each), the benches facing inward with feet on the floor, getting out beside the truck and not in the air, every seat reachable from the ground; the Ural level on six wheels; canvas on some and gone on others, also from far away; speed and turning circle on the roads; how the enemy's drivers cope with something 7.4 m long; the camera from outside.
- The rocket truck (`GUNLAB=vehicle-grad`), runs in 0.85.20.607, .613 and .619, no crash. Right: stands level, launcher flat, steers like the Ural, both men in the cab, no salvo without a crew or at 60 m, eight rockets 1 to 13 m from a target 450 m away and their tubes empty, six hits of a .50 or a charge beside the launcher end it with bursts in the air, a rifle does nothing, about 0.8 ms a frame. Changed after it, not run: the launcher goes flat again when its gunner leaves and while it drives. Not run: the quarry on Mountain Base.
- The eight-wheelers: level on eight wheels and not tipping over in turns (they weigh more than the jeep they are made from); the second axle steers; every seat from the ground, the taken ones behind a shared door too; getting out behind the ramp and beside the doors, not in the air; the ramp opens and closes, and a round goes in while it is down; the Stryker's gunner turns only the gun, his view through its sight; the BTR-80's gunner turns with the turret and gets out beside it wherever it points; the driver sees out through the windshield; the gun's rate and sound; nobody sticks through roof or walls.
- The helicopters: they stand level (the lab says 1.90 m); both rotors turn about their own hub and blur at speed; what the pilot and the door gunners see; hands on the grips; the camera at the door gun while it turns; rockets leave the pods and both fixed miniguns fire; soldiers fly them, use the Huey for attacks and get out beside it; the squad's flight in with a Black Hawk; gliding can be landed; the spin can be survived at speed; the copilot takes over in time; the small drawing is readable at half size.
- The patrol boat: it floats level with the floor dry, and sits right at the dock; the bow lifts at speed without hopping; spray and wake in the right places; every seat from the dock and from the water, and getting out into the water; the gunner's hands, his view over the bow and his feet while the gun turns; the squad's knees and guns at the sides; a flat chamber lowers its corner; how the burning one sinks; the sound of the PKB keeps its pace; driving off over the lake with the squad ends the mission.
- The river boat: it floats level (.56 m of water over the keel), lies still at the lake's east shore with nobody in it and is free once somebody steers; 74 km/h, the bow a little up, no hopping; every seat from the shore, the two at the foredeck over the bow; each of the five guns: hands, feet on the floor, the view over its shield, its arc, no rounds into its own boat; the M2 looks back and its crosshair agrees with where it hits; soldiers use the guns; a broken jet pulls to its side and mends; frame time with a full crew and all guns firing.
- The snowmobiles: they stand level (the lab says 0.85 m), skis on the snow and not in it; they steer without tipping over; the track's links run the right way and the track lies well behind when torn off; both hands on the handlebar while it turns; the passenger's feet and hands, his view past the driver, shooting ahead and to the sides; boarding each place from the side; a lost ski pulls to its side without spinning it; soldiers drive them and shoot from the back; speed on snow and over bumps; the wreck.
- The detailed cockpits of the Apache and the SuperCobra: there from the first moment in each seat, also after changing seats and after aiming; gone in third person, from a drone and in a wreck; the lettering is readable and doesn't shimmer; no holes when looking all around; the head-up glass is clear.
- The attack helicopters: the gunner's view out of the cockpit turns with the gun and doesn't shake; aiming shows the nose sight and letting go the cockpit again, and neither happens in third person; nothing of the helicopter in the sight's picture at either end of its turn; the gun's sound keeps its pace; rounds land on the crosshair; missiles leave the racks cleanly, hit what is in the sight and disappear from the rack one by one; changing to them and back with the controller; clear glass from inside (the SuperCobra's sight glass in front of the pilot too); soldiers use gun, missiles and rockets and get out on their side; the gunner takes over when the pilot is hit.
- The Mi-24 and the Little Bird: boarding each seat from both sides; the Mi-24's rotor clears the ground crew and its tail the ground when it lands nose up; the Little Bird turns quickly but not wildly (`Agile` 5.5); its pilot is hit through the open door.

## First person view

Every gunner has a sight of its own: a line in `SightStyle` (VehicleSightModel.cs, by the vehicle's `Id`) and `assets/art/sight-<id>.png`, made with docs/design/vehicle-sights (model of what is around the sight, rendered by BakeRig, then finish.py). A vehicle without a line gets the Abrams' sight. It attaches by itself when the seat is enclosed and the weapon's `aimCamera` or `overrideCamera` is the active one; a helicopter's pilot view needs nothing but the driver seat's `camera`. LT there is `SeatZoom`, for every seat with a camera of its own whose weapon has no `aimCamera`. A pilot's sight on the roof: `HeliSpec.SightGlass` and `SightR` (its glass when it is down); the piece follows `VehicleSights.PilotAim`, and the lit ring shows only in its glass. What the pilot sees otherwise: a line in `PilotLooks.Of`, and the corners of a display glass in `HeliSpec.HudGlass`.

## The view at the roof gun (fixed after the first run, 0.85.20.530)

Under the game's tank turret every second joint lies on its back. `RoofGun` straightens them from the top down, before anything is placed on them. Before that it went from the bottom up: the gun came right by itself in the game, but the gunner's eye looked straight down at the roof. His camera now has what the game's open guns have: near limit 0.1 m, zoom while aiming, no shift of the picture with every round. In the picture of the main gun's sight the roof gun is not drawn, only its shadow. Untested in game.

`SmallTurret` (the turrets from the game's carrier) had the same fault until 0.85.20.614: the shots left the barrel the right way, but the game's own axis of the gun looked at the ground. No soldier could aim the Shilka or the M163, their sight showed the roof, and the turret jumped between front and back, so hits on the dish were counted at the wrong place. It now straightens from the top down too, and `OwnTank` warns in the log if a gun hangs crooked. Untested in game.
