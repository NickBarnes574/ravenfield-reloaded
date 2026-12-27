# SO-09 attack dogs and handlers: test run

Status: Built, Automated-test verified. **Untested in game.** Base 0.85.20.66 (cd44a80); it ships in the combined build of SO-10.
Single player, Mission = Enhanced. Setting: More Match Settings, Enhanced Spec Ops: Advanced, "Attack dogs" (default On).

When a team comes: the enemy has had your team in sight for 12 s in total, then loses you for 35 s or more. Each time that
happens it may send one: 35 / 50 / 60 % on Light / Standard / Heavy, +20 % after every time it didn't. At most 1 / 1 / 2 a mission.

1. Be seen for a while, break contact, walk off 100 m or more. HQ says they're bringing a dog.
2. The team (handler with a tan roll and an orange leash on his pack, 1 or 2 soldiers, 1 dog, 2 on Heavy) goes to where you were last seen. The dog walks nose down along the way you really took.
3. Cross water or drive a few hundred metres: the trail should end there and the dog should look around.
4. When it notices you it stops and barks for about 1.5 s, then runs. A bite takes 22 health and can be dodged.
5. Shoot it: hit marker, two or three rifle hits. Try the knife, the kick, a grenade and a car.
6. Climb a roof or sit in a vehicle: it stands and barks, and the others come.
7. Kill the handler first: the dog stays with his body and attacks whoever comes near.
8. Look at: size, feet on slopes and stairs, sounds (generated, never heard by anyone yet), frame rate.

The dog, its movement and its sounds are made by our own code (So09DogMesh.cs, So09DogModel.cs): no third-party asset, no license.
Known limits: your squad's hits on a dog are rolled, without visible shots, as against drones. No co-op.

Logs: BepInEx/so01/enhanced-*.txt, lines with "dog".
