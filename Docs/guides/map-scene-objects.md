# Map prop catalog

The maintained production inventory is `Tools/MapProps/catalog.json`. Stable IDs and variant names are retained verbatim below. The exported `Assets/Art/MapProps/AssetCatalog.csv` maps them to prefab paths, dimensions, materials and triangle counts.

This index replaces the original candidate-only checklist. Add entries to the recipe and update this index when production scope changes. Asset availability does not imply interaction, navigation, lighting or other gameplay behavior. Follow [map production](../standards/map-prop-production-standard.md) and the [tool guide](../../Tools/MapProps/README.md).

| Category | Stable ID | Variants |
| --- | --- | --- |
| Ground | `ground` | Grass, Earth, Gravel, Sand, Asphalt, Paving |
| Ground | `path` | Straight, Corner, TJunction, Cross, End |
| Ground | `connector` | NarrowWide, PathPlaza, PathRoad |
| Ground | `plaza` | Square, Circle, Sector, Edge |
| Ground | `curb` | Straight, InnerCorner, OuterCorner, End, Dropped |
| Ground | `ramp` | Gentle, Short, Bottom, Top |
| Ground | `stairs` | Narrow, Wide, Landing, SideWall |
| Ground | `retaining` | Low, High, Corner, End, Cap |
| Ground | `drain` | Channel, Cover, Grate, Manhole |
| Ground | `marking` | Solid, Dashed, Arrow, Crosswalk, Hatched |
| Park | `entrance` | Complete, Pillar, Header, SingleGate, DoubleGate |
| Park | `fence` | BrickStraight, BrickCorner, BrickGate, MetalStraight, MetalCorner, MetalGate, WireStraight, WireCorner, WireGate |
| Park | `chain` | Complete, Post, Straight, Sagging, EndPost |
| Park | `bench` | Backrest, Backless, Legs, Seat |
| Park | `picnic` | Set, Table, Bench |
| Park | `bin` | Round, Recycling, Dumpster |
| Park | `lamp` | Street, Garden, Wall |
| Park | `sign` | Map, Direction, Area, Warning |
| Park | `planter` | Straight, Corner, Round, Pot |
| Park | `fountain` | Freestanding, Wall |
| Park | `bikerack` | Single, Row |
| Park | `utility` | Electrical, Inspection, Freestanding, Wall |
| Nature | `tree` | LargeRound, MediumRound, SmallRound, LargeSpreading, MediumSpreading, SmallSpreading, LargeTall, MediumTall, SmallTall |
| Nature | `treepart` | Trunk, BranchedTrunk, SparseCrown, DenseCrown |
| Nature | `bush` | Low, High, Round, Irregular |
| Nature | `hedge` | LowStraight, HighStraight, LowCorner, HighCorner, End, Entrance |
| Nature | `plants` | ShortGrass, TallGrass, SparseFlowers, DenseFlowers |
| Nature | `litter` | Leaves, Twigs, Roots, Stump |
| Nature | `log` | Whole, Broken, Short |
| Nature | `rock` | Small, Large, Flat, Cluster |
| Tunnel | `tunnelentry` | Sunken, Level, SideWall, Header |
| Tunnel | `tunnel` | Straight, Corner, TJunction, End |
| Tunnel | `tunnelsection` | RectFloor, RectWall, RectCeiling, ArchFloor, ArchWall, ArchCeiling |
| Tunnel | `support` | Column, Pilaster, Arch, Beam |
| Tunnel | `maintenance` | Niche, Door, BarGate |
| Tunnel | `pipe` | Straight, Elbow, Tee, Valve, Bracket, CableTray |
| Tunnel | `vent` | Grille, Duct, Fan |
| Tunnel | `tunnellight` | Ceiling, Wall, EntryStrip |
| Tunnel | `tunnelsign` | Entrance, Exit, Direction, Maintenance |
| Zoo | `zooentry` | TicketBooth, Turnstile, Header |
| Zoo | `enclosure` | HighFence, CageWall, GlassPanel, LowWall |
| Zoo | `servicegate` | Pedestrian, Equipment, Frame |
| Zoo | `shelter` | Shed, Cave, Canopy |
| Zoo | `habitat` | Rockery, CaveMouth, ClimbingLog, Perch, Platform |
| Zoo | `feeding` | FoodTrough, WaterTrough, FeedBarrel, StorageCrate |
| Zoo | `observation` | Deck, Stand, Window |
| Zoo | `zoosign` | Species, Number, NoFeeding |
| Villa | `villa` | SingleStorey, TwoStorey, Body, Roof, Eaves, Chimney |
| Villa | `wall` | Solid, Doorway, Window, InnerCorner, OuterCorner |
| Villa | `windowdoor` | FrontDoor, SideDoor, SingleWindow, DoubleWindow, Sill, Shutter |
| Villa | `porch` | Deck, Column, Canopy, Railing |
| Villa | `yardentry` | Gate, Pillar, Lamp, Mailbox |
| Villa | `yardprop` | TableChairs, Umbrella, Grill, Pot |
| Villa | `annex` | GarageDoor, ToolShed, Trellis, Pergola |
| Villa | `exterior` | ACUnit, Downpipe, Tap, HoseReel |
| Villa | `interior` | Sofa, TableChairs, Bed, Cabinet, Counter |
| Cabin | `cabin` | SingleRoom, Porch |
| Cabin | `woodmodule` | Wall, Doorway, Window, Corner, Roof, Ridge |
| Cabin | `cabinopening` | Door, Frame, BoardedWindow, Shutter |
| Cabin | `cabindeck` | Deck, Steps, Post, Railing |
| Cabin | `storage` | Crate, Barrel, ToolRack, Firewood |
| Cabin | `workshop` | Workbench, ChoppingBlock, Sawhorse |
| Cabin | `cabinextra` | Chimney, Flue, DoorLamp, Woodshed |
| Monument | `statue` | Person, Animal, Abstract |
| Monument | `pedestal` | Square, Round, Tall, Low |
| Monument | `memorial` | Obelisk, Stone, Plaque |
| Monument | `plinth` | Steps, Border, Mount |
| Monument | `plazadecor` | Flagpole, Flag, Column, Uplight |
| Sports | `court` | Basketball, Tennis, Football |
| Sports | `basketball` | Complete, Support, Backboard, Hoop |
| Sports | `tennis` | Post, Net, UmpireChair |
| Sports | `goal` | Large, Small, LargeNet, SmallNet |
| Sports | `courtfence` | Straight, Corner, Gate, TopRail |
| Sports | `seating` | Bleachers, Bench |
| Sports | `floodlight` | Single, Multiple |
| Sports | `sportsequipment` | Scoreboard, Locker, BallCart, Rack |
| Playground | `playgroundfloor` | Mats, Sandpit, Border |
| Playground | `slide` | Straight, Curved, Ladder, Platform |
| Playground | `swing` | Single, Double, Frame, Chains, Seat |
| Playground | `seesaw` | TwoSeat, FourSeat |
| Playground | `climbing` | Frame, RopeNet, Wall |
| Playground | `playtower` | HighPlatform, LowPlatform, Bridge, Ladder, Tube, Complete |
| Playground | `playtoy` | SpringRider, Roundabout |
| Playground | `playentry` | Gate, AgeSign, SafetySign |
| Theatre | `stage` | Straight, Corner, Steps, Ramp |
| Theatre | `backdrop` | Wall, Wing, Frame |
| Theatre | `truss` | Canopy, Post, Straight, Corner |
| Theatre | `audience` | FlatRow, TieredRow, Curved |
| Theatre | `speaker` | Upright, Monitor, Stand |
| Theatre | `stagelight` | Spotlight, Stand, Bar |
| Theatre | `performance` | Microphone, Lectern, MusicStand |
| Theatre | `backstage` | Case, Mixer, CableReel, Barrier |
| Golf | `fairway` | Tee, Fairway, Green, Rough, Edge |
| Golf | `bunker` | Small, Long, Irregular |
| Golf | `golfhole` | Complete, Cup, Pole, Flag |
| Golf | `teemarker` | RedPair, YellowPair, BluePair |
| Golf | `golfsign` | Hole, Distance, Route |
| Golf | `golfequipment` | Rake, Bag, Rack |
| Golf | `golfcart` | Complete |
| Parking | `bay` | Standard, Accessible, Angled, End |
| Parking | `parkingstop` | WheelStop, Bollard, SpeedBump |
| Parking | `parkingentry` | BarrierArm, TicketMachine, PayMachine, Booth |
| Parking | `traffic` | Cone, Roadblock, Barrier |
| Parking | `vehicle` | Sedan, SUV, Van, Pickup, Maintenance |
| Parking | `twowheeler` | Bicycle, Motorcycle |
| Parking | `parkingsign` | Parking, Exit, HeightLimit, OneWay |
| Parking | `parkingutility` | Charger, Hydrant, Mirror |
| Gameplay | `supply` | Closed, Open, Body, Lid, Lock |
| Gameplay | `radio` | Ground, Tabletop, Unit, Antenna, Panel |
| Gameplay | `glowstick` | Single, Bundle, Stand |
| Gameplay | `bossgate` | SingleClosed, SingleOpen, DoubleClosed, DoubleOpen, LiftClosed, LiftOpen |
| Gameplay | `lockdown` | Barrier, WarningSign, Beacon, Timer |
| Gameplay | `lootstorage` | Crate, Locker, Shelf |
| Optional | `water` | Pond, Shore, StoneBank, FountainBasin |
| Optional | `bridge` | Wood, Stone, Abutment, Railing |
| Optional | `gazebo` | Square, Round, Roof |
| Optional | `servicebuilding` | Toilet, Kiosk, Office |
| Optional | `cleaning` | Cart, Broom, Tools, YardWaste |
| Optional | `camping` | Tent, Chair, Basket, Blanket |
| Optional | `helicopter` | Complete, Body, Rotor, Skids |
| Park | `broadcast` | ModernTwin |
| Nature | `weedblade` | Single |
| Nature | `weedshort` | A |
| Emercom | `em_medtent` | Open, Closed |
| Emercom | `em_commandtent` | Open, Closed |
| Emercom | `em_canopy` | Square, Long, Frame, Sidewall |
| Emercom | `em_sleeptent` | Open, Closed |
| Emercom | `em_corridor` | Straight, Corner, Connector |
| Emercom | `em_floor` | Narrow, Square, Edge, Ramp |
| Emercom | `em_entry` | Complete |
| Emercom | `em_sign` | CampStanding, MedicalStanding, CommandStanding, SupplyStanding, ExitStanding, CampHanging, MedicalHanging, CommandHanging, SupplyHanging, ExitHanging |
| Emercom | `em_fence` | Straight, Corner, GateClosed, GateOpen, Screen |
| Emercom | `em_sandbag` | Single, LowStraight, HighStraight, LowCorner, HighCorner, End |
| Emercom | `em_cot` | Bare, Mattress, Blanket |
| Emercom | `em_stretcher` | Deployed, Folded, Raised |
| Emercom | `em_medcart` | Tray, Drawers |
| Emercom | `em_medcase` | SmallClosed, SmallOpen, LargeClosed, LargeOpen |
| Emercom | `em_iv` | Single, Double |
| Emercom | `em_screen` | Single, Triple |
| Emercom | `em_oxygen` | Single, Trolley |
| Emercom | `em_furniture` | LongTable, SmallTable, Chair, ChairFolded |
| Emercom | `em_board` | Standing, Desktop |
| Emercom | `em_generator` | Frame, Enclosed |
| Emercom | `em_light` | Tripod, Tower |
| Emercom | `em_power` | Box, CableStraight, CableCorner, CableRamp |
| Emercom | `em_pallet` | Empty, Crates, Covered |
| Emercom | `em_water` | Tank, Barrel, BarrelStand |
| Emercom | `em_fuel` | Jerrycan, Drum, Group |
| Emercom | `em_sink` | Single, Double |
| Emercom | `em_toilet` | Closed, Open |
| Emercom | `em_litter` | Bag, Bedroll, TarpFolded, WasteBag, TippedCrate |
| Decoration | `debris_paper` | FlatA, FlatB, CrumpledA, CrumpledB, Cardboard |
| Decoration | `debris_soft` | BagIvory, BagBlack, Wrapper, Rag |
| Decoration | `debris_container` | CanRed, CanSilver, BottleIvory, BottleOlive, Cup |
| Decoration | `debris_wood` | PlankA, PlankB, Splinters |
| Decoration | `debris_metal` | Sheet, Ring, Wire |
| Decoration | `debris_residue` | Dust, Mud, DarkSpill, Grit |
