# A Way Out There

A family-friendly space salvage and trading game. These are the words the design, the code and the in-game text use for the ship and what happens to it.

## World

**Universe**:
One save slot's shared world, which every **Crew** in that save plays in at the same time.
_Avoid_: World, save, game

**Crew**:
The players on one ship: a Pilot and, optionally, a Co-pilot.
_Avoid_: Team, party, player (for the group)

**Variant**:
A version of an item, such as Pristine or Dented, that changes what it's worth but not which market it trades in.
_Avoid_: Quality, grade, rarity

**Codex**:
The **Universe**'s shared record of every item and **Variant** found, and which **Crew** found each first.
_Avoid_: Collection, encyclopedia, log

**HUD mode**:
How much of a **Crew**'s flight HUD is on screen: Full, Compact or Hidden. Pieces still slide in briefly when something needs attention.
_Avoid_: HUD state, UI level, minimap mode

## Ship

**Hull**:
The body of a ship: its seats, its base cargo hold and the **Starting parts** it comes with.
_Avoid_: Ship type, chassis

**Slot**:
A place on a ship that holds exactly one **Part** (Cargo, Mining Laser, Tractor, Thrusters, Hyperdrive, Fuel Tank, Cosmetic).
_Avoid_: Socket, mount

**Part**:
Something installed in a **Slot** that sets how well that system works. (The content type is still named `UpgradeDefinition`.)
_Avoid_: Upgrade (for the thing itself), module, component

**Starting part**:
A **Part** that comes with a **Hull**, installed on a new ship without being bought.
_Avoid_: Default upgrade, stock part

**Tier**:
A **Part**'s rank within its **Slot**; a higher tier is better, and the **Starting part** is tier 1.
_Avoid_: Level, mark

**Upgrade**:
Buying a higher-**Tier** **Part** for a **Slot**, which replaces the one installed.
_Avoid_: Using "upgrade" to name a **Part**

**Salvaged part**:
A **Part** found floating in space as an item, which a **Crew** can sell or install for free at a port.
_Avoid_: Scrap part, loot

**Trade-in**:
The credits refunded for the **Part** an **Upgrade** replaces, scaled by its **Condition**.
_Avoid_: Resale, refund

**Engine trail**:
The colour of a ship's engine flame. A **Crew** unlocks trails by helping community goals and fits them free at a port with a paint shop. It changes how the ship looks, never how it flies.
_Avoid_: Skin, paint job, exhaust

**Badge**:
A **Crew**'s keepsake for helping meet one community goal, listed on the Crew tab at any port.
_Avoid_: Achievement, trophy, medal

## Wear and repair

**Condition**:
How healthy the **Hull** or a **Part** is, from 0% to 100%; a worn ship still flies and nothing is ever destroyed.
_Avoid_: Damage, health, HP, durability

**Wear**:
What lowers **Condition**: collisions with asteroids and debris, and overheating the tractor beam.
_Avoid_: Damage, harm

**Performance floor**:
How well a **Hull** or **Part** still works at 0% **Condition**, so wear only ever costs a little performance.
_Avoid_: Minimum efficiency

**Repair**:
Paying at a port to raise the **Condition** of the **Hull** or a **Part**, in full or partly.
_Avoid_: Heal, fix

## Deliveries

**Passenger**:
Living Cargo riding aboard a ship (a person, a cat, an outlaw) on the way to a port. Passengers are delivered, never sold.
_Avoid_: Living item, cargo (for the rider), prisoner

**Delivery**:
A contract to carry a **Passenger** to a port. It starts when a **Crew** picks the passenger up in space or accepts one on a port's Deliveries board, and it pays on arrival. Deliveries never fail.
_Avoid_: Mission, quest, job

**Bonus window**:
How long after a **Delivery** starts the **Crew** can arrive and earn its bonus on top of the reward. Arriving later still pays the reward.
_Avoid_: Deadline, time limit

**Docking** (ship to ship):
Two ships holding still side by side in space so their **Crews** can trade. One Pilot asks from the Hail menu and the other Pilot agrees. Not the same as landing at a port.
_Avoid_: Linking, boarding, connecting

**Offer**:
A proposed ship-to-ship trade: sell, buy or **Gift**, of items and credits. The receiving Pilot accepts or says no thanks; there are no counter-offers.
_Avoid_: Deal, bid, contract

**Gift**:
An **Offer** that gives items or credits for nothing back.
_Avoid_: Donation, transfer

## Dialog

**Speaker**:
Who says a line: the Ship AI, Port Control, an NPC trader, a **Passenger**, or another crew's ship. Each speaks in its own personality.
_Avoid_: Character, NPC voice, narrator

**Trigger**:
What makes a **Speaker** say something, such as CargoBayFull or PortWelcome. Every line in dialog_lines.csv has one.
_Avoid_: Event, message id, cue

**Channel**:
Where a line is heard: aboard your own ship, Port Control, open comms (NPC ships) or between crews. The comms panel colours the speaker's name by channel.
_Avoid_: Frequency, radio

**Tone**:
How a player's Ship AI talks: Helpful, Mixed (mostly helpful, sometimes cheeky) or Cheeky. Each player picks their own in the Hail menu. Cheeky is playful, never mean.
_Avoid_: Snark, attitude, sass

## Travel

**System**:
A solar system (Sol, Blue, Green, Red, Star). Each is its own area of the one game scene with its own ports, edge and Jump Ring. A ship is always in exactly one.
_Avoid_: Level, zone, sector, map

**Jump Ring**:
A fixed gate in a **System** that jumps a ship to another system it links to. The **Hyperdrive**'s jump range decides which links a ship can take; each jump costs **Fuel**.
_Avoid_: Warp gate, portal, stargate

**Fuel**:
What a jump uses up. Flying inside a system is free. Ports with Refuel fill the tank for credits.
_Avoid_: Energy, gas, power
