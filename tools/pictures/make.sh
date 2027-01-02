#!/bin/sh
# Pictures of our own guns and vehicles for the lists (assets/art/guns, assets/art/vehicles): ./make.sh [id ...]; without ids all of them, about three minutes on four cores.
# Needs mono-mcs, mono-runtime and pip install bpy imagequant pillow. Where the parts go is read from the game code's own tables (guns.cs, vehicles.cs).
set -e
cd "$(dirname "$0")"; export PICTURES="${PICTURES:-/tmp/pictures}"; S=../../src/RavenfieldController; mkdir -p "$PICTURES"
mcs -nowarn:649,414 -out:"$PICTURES/guns.exe" guns.cs $S/GunKitModel.cs $S/GunModelFile.cs $S/ScopeModel.cs $S/RoleGearModel.cs
mcs -nowarn:649,414 -out:"$PICTURES/vehicles.exe" vehicles.cs $S/VehicleParts.cs $S/VehicleKitModel.cs $S/VehicleCars.cs $S/VehicleRockets.cs $S/VehicleHelis.cs $S/VehicleHelisAttack.cs $S/VehicleHelisHind.cs $S/VehicleHelisHip.cs $S/VehicleCarriers.cs $S/VehicleTroops.cs $S/VehicleAntiAir.cs $S/VehicleVulcan.cs $S/VehicleApcs.cs $S/VehicleSleds.cs $S/VehicleBikes.cs $S/VehicleUralMoto.cs $S/VehicleBoats.cs $S/VehicleSocr.cs $S/VehicleSnocat.cs $S/VehicleJoint.cs $S/VehicleVityaz.cs $S/MountModel.cs $S/GunKitModel.cs $S/ScopeModel.cs $S/RoleGearModel.cs
mono "$PICTURES/guns.exe" ../../assets/weapons > "$PICTURES/guns.tsv"; mono "$PICTURES/vehicles.exe" > "$PICTURES/vehicles.tsv"
if [ $# -gt 0 ]; then python3 guns.py 0 1 "$@"; python3 vehicles.py 0 1 "$@"
else for k in 0 1 2 3; do (python3 guns.py $k 4; python3 vehicles.py $k 4) & done; wait; python3 grenades.py rgd5; fi
python3 small.py
