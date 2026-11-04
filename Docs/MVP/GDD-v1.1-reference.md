# GAME DESIGN DOCUMENT (GDD)

# **HELMET HUSTLE: BK CAMPUS CHAOS**

**Version:** 1.1 Revised PvP Draft  
**Date:** October 19, 2026  
**Genre:** 3D First-Person Puzzle Adventure / Arcade  
**Platform:** Windows PC  
**Game Engine:** Unity 6  
**Programming Language:** C\#  
**Game Modes:** Single-player and Online Competitive Multiplayer (PvP)  
**Maximum Players:** 4  
**Target Audience:** University students and casual PC gamers  
**Development Status:** Pre-production design draft; confirmed and proposed rules are separated in Section 18

[https\://drive.google.com/file/d/1NQ5RHsRM4ZMvnapwxX3S-dtyLAhawJOs/view?usp=sharing](https://drive.google.com/file/d/1NQ5RHsRM4ZMvnapwxX3S-dtyLAhawJOs/view?usp=sharing)

1. ## **Game Overview**

   1. ##  **Game Description**

**Helmet Hustle: BK Campus Chaos** is a 3D first-person puzzle adventure game inspired by everyday student life at Ho Chi Minh City University of Technology (HCMUT).  
\- Players take the role of university students who encounter unexpected incidents after finishing their classes. Players steal other people's belongings, solve environmental puzzles, compete for the same objective item categories, and avoid NPC detection in humorous campus situations.  
\- The game combines exploration, puzzle-solving, AI-powered NPC conversations, and arcade-style scoring.  
\- Players can play independently in Solo Mode or compete with up to three friends in timed online PvP rounds.

2. ## **Unique Selling Proposition (USP)**

**The game distinguishes itself through three core elements:**  
*\- A relatable Vietnamese university environment*  
Instead of fantasy kingdoms or fictional battlegrounds, the game recreates familiar student environments, including motorcycle parking lots, campus streets, and convenience stores.  
*\- AI-powered character interaction*  
Players can communicate with selected NPCs using natural-language text input to ask questions, collect information, and discover clues.  
*\- Competitive theft and puzzle-solving*  
Up to four players receive identical objective lists, track progress individually, steal items from the world or each other, and compete until the round timer expires.

### **Game Design Pillars**

| Pillar | Description |
| ----- | ----- |
| Exploration | Discover clues by exploring familiar environments |
| Puzzle-solving | Solve logical and environmental challenges |
| Competitive Interaction | Compete for objective items while avoiding NPCs |
| AI Interaction | Communicate with NPCs for information and hints |
| Accessibility | Simple controls and short, enjoyable game sessions |

2. ## **Target Audience and Market Positioning**

   1. ## Primary Audience

The primary target audience consists of university students aged approximately 18–25 who enjoy casual games, humorous scenarios, and competitive social experiences.

2. ## Player Motivations

Players are expected to enjoy:

* Solving short but meaningful puzzles.  
* Exploring recognizable Vietnamese environments.  
* Playing and communicating with friends.  
* Experimenting with interactive NPC conversations.  
* Earning rewards and customizing their characters.

  3. ## Genre Positioning:

- The primary genre is **Puzzle Adventure**, supported by Arcade mechanics.  
- Puzzle mechanics provide the main gameplay challenge, while arcade mechanics introduce scoring, objective-based round scoring, and replayability.  
- The game is not designed as a competitive first-person shooter. Its primary focus is investigation, exploration, and interaction.

  4. ##  Reference Games

| Reference | Relevant Design Inspiration |
| ----- | ----- |
| *Escape Simulator* | Interactive objects, first-person exploration, environmental puzzles |
| *Overcooked\! 2* | Team communication and shared objectives |
| *left 4 dead 2* | Cooperative exploration, humorous multiplayer situations, progression through repeated missions |
| *Phasmophobia* | The cooperative playstyle, thrill and experience |

These references serve as inspiration for specific mechanics rather than templates to reproduce.

3. ## **Story and Game World**

   1. ## **Narrative Background**

- After completing a long university lecture, the protagonist returns to the campus parking area, expecting to ride home.  
- The student decides to steal belongings from the campus parking lot rather than recover a missing personal helmet.  
- The parking attendant and student witnesses observe activity around valuable belongings and restricted areas.  
- Clues about helmets, raincoats, side mirrors and access puzzles are distributed across the parking lot.  
- The player investigates item locations, questions NPCs and solves puzzles to obtain other people's belongings while avoiding detection.  
- The MVP takes place entirely in Level 1; additional locations and missions are future content.

  2. ## **Main Character**

- **Character Name:** The BK Student  
- **Background:** A university student studying at a fictional campus inspired by HCMUT.  
- **Role:** Playable protagonist.  
- **Main Objective:** Steal objective items by investigating the environment, solving puzzles and avoiding NPCs.

**Abilities:**

* Walk, run, and rotate the camera.  
* Interact with objects.  
* Collect and examine clues.  
* Communicate with NPCs.  
* Compete with other players and steal their carried items in PvP.  
* Equip a default appearance; cosmetic purchases and additional skins are post-MVP content.  
* Take others’ Belongings   
* Pickup other’s drops

  3. ## **Non-Playable Characters (NPCs)**

NPCs play an essential role in both gameplay progression and player interaction. Depending on their roles, they can provide information, detect suspicious activities, chase players, or offer items for purchase.

| NPC | Role | Gameplay Function |
| ----- | ----- | ----- |
| **Parking Attendant** | Guard / Informant | Provides information about the parking area through AI conversations. Patrols designated areas, detects suspicious behavior, and chases players who are caught stealing. |
| **Student Witness** | Witness / Pursuer | Shares information and hints through AI conversations. Observes player activities, alerts nearby guards, and may chase players when witnessing theft. |
| **Convenience Store Clerk** | Shopkeeper / Informant | Operates an in-game shop where players can purchase useful items using earned points. Provides information and hints through AI-powered conversations. |
| **Campus Prankster** | Rival / Obstacle | Competes with players for target items, creates distractions, and introduces additional challenges during missions. |

### 

4. ## **NPC Behavior and Interaction**

- *NPCs react dynamically to player actions and environmental conditions:*  
+ **Friendly Interaction**: Players can communicate with NPCs to gather information, receive hints, and discover potential opportunities.  
+ **Suspicion and Detection**: Guards and witnesses become suspicious when players approach restricted areas or attempt to steal items.  
+ **Chase Mechanic**: When theft is detected, guards and witnesses may pursue the player using AI pathfinding. Capture consequences are defined by the proposed individual penalty rule in Section 18; one capture does not end the PvP round.  
+ **Trading System**: The Convenience Store Clerk allows players to exchange earned points for useful items that assist with future missions.

 

4. ## **Core Gameplay Loop**

   1. ## **Main Loop \[legacy illustration; revised timed PvP flow is specified in Section 18\]**

**![][image1]**

2. ## **Gameplay Phases**

| Phase | Player Action | Feedback / Game Response |
| ----- | ----- | ----- |
| **Mission Briefing** | Receive mission objectives and identify the required items to steal. | Mission objectives and target item descriptions are displayed. |
| **Exploration** | Explore the environment, locate target items, observe NPC patrol routes, and identify potential escape routes. | Interactive objects, NPCs, and environmental clues become discoverable. |
| **Investigation & Interaction** | Gather information, inspect objects, and communicate with NPCs to obtain hints. | NPCs provide information through AI conversations, and discovered clues are recorded in the mission journal. |
| **Puzzle-solving** | Solve environmental puzzles, and find ways to access target items without being detected. | Restricted areas become accessible, obstacles are removed, and new opportunities are unlocked. |
| **Theft & Item Collection** | Steal the required items while avoiding guards and witnesses. Continue exploring if any required items remain uncollected. | Inventory and mission progress are updated. Suspicious actions may increase NPC alert levels. |
| **NPC Detection & Pursuit** | Avoid NPC detection or escape when guards and witnesses initiate a chase. | NPCs become suspicious, pursue the player, or return to patrol after losing the player. |
| **Timed Competition and Round Resolution** | Collect objective items, protect them from opponents and NPCs, and continue playing until the round timer expires. | The round ends only at the host-controlled deadline; completing all objectives early does not end play. |
| **Individual Capture** | Get caught by an NPC during exploration, theft or pursuit; apply the proposed individual penalty without ending the PvP round. | The proposed capture penalty affects only the captured player; the PvP round continues until timeout. |
| **Rewards & Scoring** | Receive rewards according to valid individual objectives, using the proposed final-snapshot scoring rule. | The round results screen displays individual objectives, final scores and rewards; no Level 2 unlock is required in the MVP. |
| **Shop & Progression** | Post-MVP only: optional shops may spend saved objective rewards; the MVP starts another Level 1 round. | Shop and cosmetic progression are future extensions and do not gate MVP round completion. |

**Gameplay Rules:**

* NPC detection and pursuit can occur throughout the mission, not only during the theft phase.  
* A capture affects the individual player under the proposed penalty rule; it does not end the PvP round.  
* A PvP round ends only when its fixed timer expires, even if a player satisfies all objectives earlier; no exit trigger is required.  
* Shops and purchasable support items are optional post-MVP extensions; no purchase is needed to replay Level 1\.  
* In PvP Mode, players receive identical objective definitions but maintain individual inventory, clue knowledge, progress and rewards while competing for shared-world items.

  3. ## **Typical Session**

- Each round has a fixed duration selected before it starts; 10 minutes is an initial proposal, not a measured balance value. Player completion speed does not change the deadline.  
- Players begin by exploring the environment and gathering information about the target items. They must then solve puzzles, identify suitable opportunities to steal, and avoid being caught by NPCs.  
- If detected, players may evade pursuit and continue competing until the round deadline; escaping the map is not a victory condition. Round rewards are based on individual objectives; shops, support items and cosmetic purchases are post-MVP content.  
- In PvP Mode, up to four players investigate, solve puzzles, steal from the world or opponents, and avoid NPCs until timeout.  
- The exact session duration and difficulty will be refined through playtesting.

5. ##  **Game Modes**

   1. ## **Single-player Mode**

- Single-player Mode allows one player to complete every mission independently.  
- All mandatory objectives must remain solvable without assistance from other players.  
- Any puzzle involving multiple interactions must also have a sequential solution for one player.  
- Example: Two switches control a parking gate. In Solo Mode, activating the first switch keeps it active for a sufficient period, allowing the player to reach and activate the second switch.

  2. ##  **Online Competitive Mode (PvP)**

- Online PvP Mode supports 2–4 players.  
- All players explore the same level with identical objective lists but separate progress, inventory and scores.  
- Key features include:  
* Private multiplayer rooms.  
* Room creation and joining through a code.  
* Maximum of four players per session.  
* Synchronized player movement.  
* Identical objective definitions with individual progress and discovered clues.  
* Shared physical door and puzzle states; individual clue knowledge and item ownership.  
* Competitive item collection and theft between players.  
* Individual player appearance; expanded cosmetic customization is post-MVP.

  3. ##  **Multiplayer Rules**

* The room creator acts as the host.  
* The host maintains authoritative control over number of people, start button.  
* Players joining the same session must observe consistent gameplay states.  
* In the MVP, players join the lobby before the mission starts. Joining a mission already in progress is not required.  
* If the host disconnects, the current multiplayer session ends and the remaining players return to the lobby with an explanatory message.

6. ## **Game Mechanics**

   1. ## **Character Movement**

Players navigate the 3D world using standard first-person controls.

| Input | Action |
| ----- | ----- |
| W / A / S / D | Move |
| Mouse | Look around |
| Left Shift | Sprint |
| E | Interact with object or NPC |
| Tab | View mission objectives and Individual clue discoveries |
| Enter | Open NPC text conversation when interacting |
| Esc | Open pause/settings menu |
| Mouse Click | Select dialogue options or inspect interactive UI |

-  Jumping and combat are outside the initial MVP scope.

  2. ## **Object Interaction**

Players can interact with objects and NPCs throughout the game environment to gather information, solve puzzles, steal target items, and access useful services.

**Interactive objects include:**

* **Target Items:** Motorcycle helmets, raincoats, side mirrors, and other mission-related objects.  
* **Environmental Objects:** Parking tickets, lockers, security cameras, switches, and hidden clues.  
* **NPCs:** Parking Attendants, Student Witnesses, and Convenience Store Clerks.  
* **Shop Objects:** Store counters and purchasable items that help players complete missions.

**Interaction Rules:**

* Maximum interaction distance: **2.5 meters**.  
* A centered crosshair identifies the object currently targeted by the player.  
* An interaction prompt appears when a valid object is within range and visible.  
* Pressing **E** activates the corresponding interaction.  
* Interacting with an NPC opens a dialogue interface or shop menu, depending on the NPC's role and current state.  
* Stolen items are added to the player's inventory and update mission progress.  
* Objects that are too far away, blocked by obstacles, or unavailable cannot be interacted with.

The interaction system uses **3D Raycasting and Collision Detection** to determine whether an object can be selected and interacted with.

In PvP Mode, important interactions such as item collection and puzzle activation are validated by the host and synchronized across connected players.

3. ##  **Clue Collection**

Players collect clues and information to identify target items, solve environmental puzzles, and plan their actions while avoiding NPC detection.  
Clues can be discovered by exploring the environment, inspecting objects, and communicating with NPCs through AI-powered conversations.  
**Each clue contains:**

* Unique clue identifier.  
* Name and description.  
* Associated level and location.  
* Collection or discovery status.  
* Relationship to mission objectives or puzzles.

Individual clue discoveries are recorded in a **Mission Journal**, allowing players to review information throughout the mission.  
In PvP Mode, discovered clues update only the discovering player's journal to support individual investigation and competitive planning.

4. ## **Puzzle-solving**

\- Puzzles require players to observe their surroundings, gather information, and apply logical reasoning to access target items and complete mission objectives.  
\- Some puzzles may require interaction with environmental objects, while others depend on information obtained through NPC conversations.  
\- In PvP Mode, players independently gather clues and compete for access to shared-world items; other players may exploit an already opened route.  
\- All mandatory puzzles remain solvable in Single-player Mode.  
Puzzles should reward observation, logical reasoning and competitive planning rather than random guessing.

5. ## **Round Resolution and Individual Capture**

\- The round ends at timeout; the host then resolves each player's objectives and rewards. Finishing all objectives early does not end the round.  
**\- Round Resolution Conditions:**

* Each player's achieved objectives are evaluated individually; collecting every target is not required to end the round.  
* The host-controlled round timer has expired; no exit is required.  
* Capture consequences follow the proposed individual penalty rule and do not end the PvP round.

\- At timeout, the host freezes the round snapshot, calculates individual objective scores and displays the Round Results screen.  
\- Players receive objective-based rewards. Shops, cosmetic purchases and additional levels are future content and are not MVP completion requirements.  
**\- Individual Capture Conditions:**

* An NPC successfully catches the player during exploration, theft, or escape.  
* Proposed rule: capture returns the player's held items to their home locations and temporarily removes the player from action before respawn; the PvP round continues.  
* The game displays individual capture feedback; final results are shown when the round timer expires.

\- Detection starts suspicion or pursuit rather than ending the round; a confirmed capture applies the proposed individual penalty.  
\- In PvP Mode, objective definitions are identical but inventory, progress and rewards are individual. Capture consequences remain proposed pending approval; there is no team-wide loss.

7. ## **Level Design**

## **Level: The Helmet Heist**

**Location:** University Motorcycle Parking Lot

**Environment:**Sunny or rainy weather selected randomly for Level 1

**Estimated Duration:** Fixed configurable duration; 10 minutes proposed for playtesting

**Main Objective:** Steal helmets, raincoats, side mirrors and other configured objective items; compete for possession while avoiding NPCs until timeout.

**Level Description:**  
\- After finishing a long day of classes, the protagonist, a student at HCMUT, realizes they need a motorcycle helmet to get home. Instead of purchasing one, they decide to steal a helmet from the university parking lot.  
\- The parking area contains parked motorcycles, numbered parking rows, a security booth, storage lockers, surveillance cameras, and several NPCs, including a Parking Attendant and Student Witnesses.  
\- Players must explore the environment, gather information about the target helmet, observe NPC patrol routes, and solve puzzles to gain access to the target item.  
\- The Parking Attendant and Student Witnesses can provide useful information through AI-powered conversations. However, they also monitor the environment and may chase players if suspicious activities or theft are detected.  
\- Players compete for multiple objective item categories and continue playing until the fixed round timer expires.

#### **Level Objectives**

| Objective | Player Action | Game System |
| ----- | ----- | ----- |
| Explore the parking lot | Navigate the environment, locate the target helmet, and identify potential escape routes. | 3D Movement and Collision Detection |
| Interact with NPCs | Communicate with the Parking Attendant and Student Witnesses to gather information. | AI-powered NPC Conversation |
| Observe NPC behavior | Identify patrol routes and avoid attracting attention. | NPC AI, Pathfinding, and Vector Calculations |
| Gather clues | Inspect parking tickets, signs, lockers, and other interactive objects. | 3D Raycasting and Object Interaction |
| Solve the locker puzzle | Combine discovered clues to unlock the storage locker containing the target helmet. | Puzzle Logic and State Management |
| Steal objective items | Collect the target item while avoiding NPC detection. | Item Interaction, Inventory, and Detection System |
| Escape NPC pursuit | Avoid or escape from the Parking Attendant and Student Witnesses if detected. | NPC AI, Pathfinding, and Collision Detection |
| Complete the mission | Retain valid objective items until timeout; resolve individual scores from the final round state under the proposed scoring rule. | Trigger Detection, Mission Validation, and Scoring |

* #### **NPC Behavior:**

  * **Parking Attendant:** Patrols the parking area and provides general information through AI conversations. If suspicious behavior is detected, the attendant enters an alert state and may chase the player.  
  * **Student Witness:** Provides hints about parking locations and objects. If the witness observes a theft, they can alert nearby guards or chase the player.  
  * NPC detection is based on distance, field of view, and line-of-sight checks.

* #### **Competitive Feature**

* In PvP Mode, up to four players compete for objective items until the round timer expires.  
* Players independently gather clues, question NPCs, observe patrols, solve access puzzles and steal items from the world or opponents.  
* World puzzle changes are synchronized; proposed rule: clue knowledge, carried items and objective progress remain individual and host-validated.  
* All mandatory objectives remain achievable in Single-player Mode.

* #### **Victory Condition**

* Individual possession of helmet, raincoat, mirror and other configured objective items is evaluated at timeout.  
* The round timer expires and the host resolves individual objective results.  
* Capture consequences follow the proposed individual penalty rule and do not end the PvP round.  
- Proposed rule: capture penalizes only that player and returns their carried items; the PvP round continues.  
- Round resolution awards objective-based rewards; the MVP contains Level 1 only and does not unlock Level 2\.

8. ##  **Artificial Intelligence System**

   1. ## **AI Objectives**

The AI system has two purposes:

1. Enable natural-language conversations with selected NPCs.  
2. Control autonomous NPC movement and behavior.

   2. ##  **AI-powered NPC Conversations**

- Players can type questions to an NPC using a dialogue interface.  
* The proposed conversation pipeline is:

![][image2]

* The AI service generates natural-language dialogue based on controlled NPC context.  
* However, the AI model must not directly modify the mission state.  
* Clue discovery and puzzle progression are handled through deterministic game logic.  
* In PvP, the host validates interactions; the shared gameplay state is synchronized separately from NPC text.  
* AI generates dialogue only. Game code controls inventory, puzzle states, score and mission progress.

  3. ## **AI Implementation**

The proposed implementation uses:

* An external language model accessed through a secure backend.  
* Defined NPC character profiles.  
* Level-specific knowledge and clues.  
* Conversation history within the current dialogue session.  
* Structured response validation.  
* Predefined fallback dialogue when the AI service is unavailable.

The NPC may communicate these facts naturally but cannot invent new mission-critical information.

4. ### **AI NPC Movement**

* The campus prankster uses a simple finite-state machine:

![][image3]

* Detection logic:   
  * Distance \+ FOV (dot product) \+ LOS (raycast)  
* The Campus Prankster uses a Finite State Machine (FSM) consisting of five states: Idle, Patrol, Detect Player, Escape, and Return to Patrol.  
* The NPC follows predefined patrol routes using navigation waypoints. When a player enters its detection range, the Prankster evaluates the player's position, field of view, and line of sight. If the threat is confirmed, it enters the Escape state and navigates toward a safe location.  
* After maintaining a safe distance and losing sight of the player, the Prankster returns to its patrol route. If the player is detected again, the NPC resumes escaping.\\  
* Technical implementation: Unity NavMeshAgent, Vector3.Distance, Vector3.Dot, Physics.Raycast, and a Finite State Machine.

9. ##  **Networking and Multiplayer Architecture**

   1. ## **Networking Objective**

The networking system must enable up to four players to interact within the same 3D environment while maintaining consistent game states.

2. ### **Proposed Networking Technology**

| Game Engine: | Unity 6 |
| :---- | :---- |
|  **Networking Framework:** |  Netcode for GameObjects |
| **Transport:**  | Unity Transport |
| **Session Management:** | Unity Multiplayer Services |
| **Connectivity:** | Relay-based connections |

   3. ### **Host-Authoritative Architecture**

* One player acts as the host, running the authoritative mission logic.  
* Other players connect as clients.  
* The host validates important actions before updating shared states.

  4. ### **Synchronized Data**

**The following data must be synchronized:**

| Data | Synchronization Requirement |
| ----- | ----- |
| Player position and rotation | Regular updates |
| Player animations | State changes |
| Individual clue discoveries | Reliable owner-scoped updates validated by the host |
| Door and locker states | Reliable state updates |
| Puzzle progress | Authoritative state updates |
| Mission completion | Reliable event |
| NPC state | Host-controlled updates |

5. ### **Networking Constraints**

* Maximum four connected players.  
* Players cannot interact with objects outside their allowed range.  
* Mission rewards cannot be claimed repeatedly.  
* Shared puzzle states must be consistent across clients.  
* Host disconnection is handled by ending the current session in the MVP.

10. ## **Physics, Collision, Vector mathematics and machine learning**

    1. ### **System Overview and Objectives**

* The MVP uses 3D physics, collision detection, vector mathematics, deterministic NPC AI and constrained dialogue; trained machine learning is an optional P2 research extension.  
* These systems support realistic environmental interactions, NPC perception, autonomous navigation, pursuit behaviors, and progressively challenging missions.

**The main technical objectives are:**

1. Implement accurate 3D player movement and environmental collision detection.  
2. Enable players to interact with objects using raycasting and distance calculations.  
3. Develop NPCs capable of detecting, chasing, or escaping from players.  
4. Apply vector mathematics to movement, field-of-view calculations, and spatial reasoning.  
5. Explore machine learning techniques that improve NPC decision-making.  
6. Introduce adaptive difficulty based on player performance.  
7. Maintain consistent NPC behavior and mission states in multiplayer sessions.

**Proposed Technology Stack**

| Component | Technology |
| ----- | ----- |
| Game Engine | Unity 6 |
| Programming Language | C\# |
| Physics Engine | Unity 3D Physics |
| Player Movement | Unity CharacterController |
| Collision Detection | 3D Colliders, Triggers, and Raycasting |
| NPC Navigation | Unity NavMesh / NavMeshAgent |
| NPC Behavior | Finite State Machine (FSM) |
| NPC Machine Learning | Unity ML-Agents Toolkit |
| Learning Algorithm | Proximal Policy Optimization (PPO), proposed |
| Adaptive Difficulty | Performance-Based Difficulty Controller |
| Multiplayer Synchronization | Host-Authoritative Network Logic |

2. ### **Collision Detection**

Collision detection determines whether objects intersect or interact within the 3D environment.

The system supports realistic player movement, physical obstacles, item interactions, environmental triggers, and NPC detection.

#### **Collision Geometry**

Different collider types are selected according to the characteristics of each object.

| Game Object | Collider Type | Purpose |
| ----- | ----- | ----- |
| Player | CharacterController (Capsule Shape) | Prevents the player from moving through walls, motorcycles, and obstacles. |
| Parking Attendant | Capsule Collider / NavMeshAgent | Represents the NPC's physical presence and supports movement. |
| Student Witness | Capsule Collider / NavMeshAgent | Supports NPC movement and physical collision. |
| Campus Prankster | Capsule Collider / NavMeshAgent | Supports autonomous escape and obstacle avoidance. |
| Motorcycle | Box or Compound Colliders | Prevents players and NPCs from passing through motorcycles. |
| Walls and Buildings | Box Colliders | Define environmental boundaries. |
| Motorcycle Helmet | Collider / Interaction Hitbox | Allows the player to select and steal the target item. |
| Raincoat / Side Mirror | Collider / Interaction Hitbox | Allows target item interaction and collection. |
| Locker / Switch | Box Collider | Supports puzzle interactions. |
| Detection Zone | Trigger Collider | Detects when a player enters a specified area. |
| Optional Boundary Zone | Trigger Collider | Optional map-boundary feedback only; not an MVP victory trigger. |
| Movable Objects | Collider \+ Rigidbody | Enables physical movement when required by a puzzle. |

#### **Collision Detection Methods**

- **Bounding Volume Collision**

Simple collision shapes, including boxes, spheres, and capsules, are used to approximate objects.

These shapes reduce computational complexity compared to detailed mesh-based collision geometry.

- **Trigger-Based Detection**

Trigger colliders detect overlapping objects without creating a physical collision response.

- **Raycasting**

Raycasting detects objects along a specified direction.

In Helmet Hustle, raycasting supports:

* Identifying interactable objects.  
* Detecting objects blocking an NPC's line of sight.  
* Inspecting puzzle elements.  
* Checking the direction of reflected light in environmental puzzles.

- **Continuous Collision Detection**

\- For fast-moving physics objects, continuous or swept collision checks may be used to reduce the risk of objects passing through thin obstacles between physics updates.  
\- This is primarily relevant to advanced physical puzzle elements rather than normal first-person movement.

3. ### **Vector Mathematics**

Vector mathematics is used to represent positions, directions, velocities, distances, and spatial relationships in the game world.

The game uses a three-dimensional coordinate system consisting of the X, Y, and Z axes.

#### **Player Movement**

Player movement is calculated using direction vectors, movement speed, and elapsed time.

**Movement Formula:**

| New Position \= Current Position \+ Direction × Speed × Delta Time |
| :---: |

Where:

* Direction: Normalized movement direction.  
* Speed: Player movement speed.  
* Delta Time: Time elapsed between frames.

#### **Distance Calculation**

| Distance(A, B) \= |Position B − Position A| |
| :---: |

#### **Direction and Normalization**

A direction vector from an NPC to a player is calculated as:

| Direction \= Player Position − NPC Position |
| :---: |

The result is normalized when only direction is needed.

Normalized vectors are used for:

* NPC orientation.  
* Player tracking.  
* Field-of-view calculations.  
* Movement direction.  
* Escape route selection.

####  **Dot Product and Field of View**

The dot product determines whether the player is positioned within an NPC's field of view.

**Dot Product Formula:**

| $a\ ·\ b\ =\ |a|\ ×\ |b|\ ×\ cos(θ)$ |
| :---: |

For normalized direction vectors:

| $a\ ·\ b\ =\ cos(θ)$ |
| :---: |

#### **Raycasting for Object Interaction**

If the ray hits a valid interactable object within the configured interaction range, the game displays an interaction prompt.

The interaction is only accepted when the object is valid, available, within range, and not blocked by an obstacle.

#### **Vector Reflection \[P2 proposal outside MVP\]**

**Reflection Formula:**

| $r\ =\ d\ -\ 2(d\ ·\ n)n$ |
| :---: |

Where:

* d: Normalized incoming direction.  
* n: Normalized surface normal.  
* r: Reflected direction.

  4. ### **Collision Response and Physics-Based Interactions**

Collision response determines what happens after contact or overlap is detected.

####  **Physical Collision Response**

- [ ] When a player moves toward a wall or motorcycle, the character controller constrains movement and prevents penetration.  
- [ ] Movable physics objects may use Rigidbodies to respond to forces and collisions.  
- [ ] Static obstacles do not require simulated Rigidbody motion.

####  **Trigger Response**

Trigger colliders detect events without physically blocking movement.

* Entering a restricted area increases suspicion under the configured detection rules.  
* Entering a map boundary does not finish the round; only the host-controlled timer initiates normal round resolution.  
* Entering an NPC detection trigger initiates additional perception checks.

Entering a detection trigger alone does not guarantee that an NPC can see the player.

#### **NPC Catch Detection**

When an NPC is pursuing a player, the game continuously checks the distance and physical conditions required for capture.

A capture is confirmed when the NPC reaches the player under valid catch conditions.

**Proposed capture condition:**

* The NPC is in the Chase state.  
* The player is within the configured capture range.  
* The NPC has a valid, unobstructed opportunity to capture the player.  
* The host confirms the capture event.

Once confirmed:

**Proposed rule: a confirmed capture resets that player's held items and applies a respawn delay; the PvP round continues.**

The game does not automatically restart the mission.

In PvP Mode, capture affects the captured player only. Respawn/reset details are proposals for review in Section 18\.

5. ### **NPC Artificial Intelligence and Behavioral Models**

NPCs use autonomous behavior systems to react to players and their surroundings.

The initial implementation uses Finite State Machines and navigation algorithms.

Machine learning is proposed as an advanced extension for selected NPC decisions.

- #### **Parking Attendant AI**

The Parking Attendant acts as a guard and informant.

- **Behavioral States:**

| State | Behavior |
| ----- | ----- |
| Idle | Remains at a designated location. |
| Patrol | Moves along predefined parking lot routes. |
| Suspicious | Reacts to potentially suspicious player activity. |
| Investigate | Moves toward the suspected location. |
| Chase | Pursues a confirmed target player. |
| Search | Searches the last known player location after losing sight. |
| Return to Patrol | Returns to the normal patrol route. |

The NPC uses field-of-view calculations, raycasting, distance measurements, and NavMesh pathfinding.

- #### **Student Witness AI**

The Student Witness provides information through conversations but can also detect theft.

- **Behavioral States:**

When a witness observes a theft, the NPC may alert nearby guards or pursue the player, depending on the configured behavior.

The witness must have a valid perception event before triggering an alert.

- #### **Campus Prankster AI**

The Campus Prankster acts as a rival character who creates additional challenges and avoids threatening players.

- **Behavioral States:**

The Prankster patrols designated locations and evaluates nearby player positions.

When a player is detected and considered a threat, the Prankster moves toward a safe destination using NavMesh pathfinding.

After losing sight of the player and reaching a safe distance, the NPC returns to its normal behavior.

- ####  **Convenience Store Clerk AI**

The Convenience Store Clerk supports two primary functions:

* Conversational interaction using an AI-powered dialogue system.  
* Selling items and cosmetic skins through the in-game shop.

The clerk's conversational AI is separated from the shop's purchase validation and inventory logic.

Purchases and mission states remain controlled by the game's deterministic systems.

6. ### **Machine Learning for NPC Decision-Making**

Machine learning is proposed to improve selected NPC behaviors beyond predefined state transitions.

The game may use Reinforcement Learning to train NPCs to make decisions based on their observations and previous training experiences.

- #### **Proposed Machine Learning Framework**

The project proposes using the **Unity ML-Agents Toolkit** to create a training environment for selected NPCs.

In the proposed implementation, an agent interacts with the training environment, observes its current state, selects actions, and receives rewards or penalties.

Through repeated training episodes, the agent learns a policy intended to improve its decisions.

The Proximal Policy Optimization (PPO) algorithm is proposed for initial experimentation.

- #### **NPC Observation Space**

A learning-based guard NPC may observe the following information:

| Observation | Description |
| ----- | ----- |
| NPC Position | Current position in the environment. |
| NPC Direction | Current orientation and movement direction. |
| Player Relative Position | Direction and distance to a detected or last-known player position. |
| Player Visibility | Whether the player is currently visible through valid perception checks. |
| Player Movement | Observable player movement behavior. |
| Last Known Player Location | Most recent confirmed player location. |
| Distance to Obstacles | Nearby obstacle information. |
| Current Alert State | Normal, suspicious, investigating, or pursuing. |
| Time Since Detection | Time elapsed since the player was last observed. |

The learning agent must not receive hidden player information that would be unavailable through the game's intended perception system.

- #### **NPC Action Space**

The learning model may select high-level actions such as:

* Continue patrolling.  
* Investigate a suspicious location.  
* Move toward the last known player position.  
* Pursue a visible player.  
* Select a search waypoint.  
* Return to the normal patrol route.

Unity NavMeshAgent remains responsible for navigation and obstacle avoidance.

This separates learned decision-making from low-level pathfinding.

- #### **Reward Function**

During training, the agent receives rewards or penalties based on its behavior.

| Training Event | Proposed Learning Signal |
| ----- | ----- |
| Correctly identifies a visible player | Positive reward |
| Successfully reaches a valid pursuit target | Positive reward |
| Successfully catches a player during training | Positive reward |
| Selects a productive search location | Small positive reward |
| Repeatedly becomes stuck | Negative reward |
| Attempts an invalid action | Negative reward |
| Pursues a target using invalid hidden information | Disallowed by observation design and validation |
| Repeatedly performs ineffective actions | Small negative reward |

Reward values and weights will be tuned through training experiments.

A reward design must discourage unintended shortcuts and prevent NPCs from exploiting the training environment in unrealistic ways.

- #### **Machine Learning Workflow**

![][image4]

* The training environment should contain representative obstacles, patrol routes, detection conditions, and player movement patterns.  
* Assess success rate on unseen layouts, false detections, catch fairness and host inference cost.  
* After training, the selected model is evaluated against the original rule-based NPC.  
* Only models demonstrating acceptable behavior and performance are integrated into the playable game.  
* Training is performed offline. The released game uses a trained inference model rather than continuously retraining NPCs during active multiplayer sessions.

- #### **Rule-Based and Learning-Based NPC Comparison**

| Criterion | Rule-Based NPC | Learning-Based NPC |
| ----- | ----- | ----- |
| Decision Logic | Predefined conditions | Trained policy |
| Behavior | Predictable | May adapt across different observed situations |
| Development Complexity | Lower | Higher |
| Training Requirement | No training required | Requires training and evaluation |
| Debugging | Relatively straightforward | More difficult to interpret |
| Gameplay Reliability | Easier to control | Requires extensive validation |
| MVP Priority | Required | Advanced feature |

The rule-based implementation serves as the default fallback if the machine learning model is unavailable or produces unsuitable behavior.

7. ### **Adaptive Difficulty Using Player Performance and Machine Learning**

The game aims to create increasingly challenging missions as players gain experience.

![][image5]

Difficulty progression is based on a combination of predefined level configurations and performance-based adaptation.

- ####  **Player Performance Data**

The game may record non-identifying gameplay statistics, including:

| Performance Metric | Description |
| ----- | ----- |
| Objective Completion Time | Time to satisfy an objective; a measurement only, not an early round-ending condition. |
| Number of Detections | Number of times NPCs detect the player. |
| Number of Chases | Number of pursuit events triggered. |
| Mission Success Rate | Proportion of successfully completed attempts. |
| Puzzle Completion Time | Time spent solving required puzzles. |
| Number of Failed Attempts | Number of unsuccessful mission attempts. |
| Items Used | Number and type of support items consumed. |
| Player Count | Number of players in PvP Mode. |

These metrics can be used to estimate the difficulty experienced by a player or the round as a whole.

- #### **Difficulty Parameters**

The difficulty controller can modify selected gameplay parameters.

| Parameter | Easy | Normal | Hard |
| ----- | ----- | ----- | ----- |
| NPC Patrol Speed | Slow | Moderate | Fast |
| Detection Range | Short | Medium | Long |
| Suspicion Accumulation | Slow | Moderate | Fast |
| NPC Search Duration | Short | Medium | Long |
| Patrol Route Complexity | Simple | Moderate | Complex |
| Puzzle Complexity | Fewer steps | Moderate steps | More steps |
| Environmental Obstacles | Fewer | Moderate | More |
| Time Pressure | Low | Moderate | Higher |

These are qualitative design targets. Actual numeric values must be balanced through playtesting.

Difficulty changes must not create impossible puzzles or eliminate all viable escape routes.

- #### **Performance-Based Difficulty Adjustment**

* Post-MVP proposal: a rule-based controller may select a validated configuration before a round; the same configuration applies to every PvP player.  
* Difficulty adjustments are limited to predefined levels and validated configuration ranges.  
* This provides a reliable baseline before implementing machine learning.

- #### **Machine Learning-Based Difficulty Prediction**

* An advanced version may train a supervised learning model using previously collected gameplay data.  
* The model receives gameplay performance metrics and predicts an appropriate difficulty tier for the next mission.

**Proposed Pipeline:**

* The model may use a decision tree, classification model, or another lightweight supervised learning approach.  
* Unlike a purely rule-based system, a trained model may discover relationships between several performance metrics.  
* However, the model can only be considered machine learning-based after it has been trained and evaluated on suitable data.  
* If insufficient training data is available, the system uses the rule-based difficulty controller.

- #### **Progressive Level Complexity**

Later levels introduce additional challenges through predefined and validated level configurations.

**The Helmet Heist**

* Small parking lot.  
* Few active guards.  
* Simple patrol routes.  
* A basic locker-code puzzle.  
* Introduction to stealth and NPC detection.

**Future Levels**

* Additional levels may introduce coordinated NPC behaviors, more complex puzzle dependencies, alternative routes, and advanced environmental mechanics.  
* Machine learning-based difficulty selection may choose among these validated configurations.  
* It does not automatically guarantee the generation of entirely new or solvable 3D maps.

  8. ### **Machine Learning Curriculum and Level Generation**

During NPC training, the environment can gradually introduce:

1. An empty area with one player target.  
2. Obstacles that block direct movement.  
3. Multiple possible escape paths.  
4. Hidden player positions and line-of-sight restrictions.  
5. More complex patrol and pursuit scenarios.  
- **Curriculum learning for NPC training is separate from difficulty progression for human players.**

For procedural level variations, the game may rearrange validated objects, patrol routes, clue locations, and environmental obstacles within predefined constraints.

Each generated configuration must satisfy the following conditions:

* Required objectives remain accessible.  
* Puzzles have valid solutions.  
* At least one playable route reaches each required objective and its clue sources; no exit-based completion is required.  
* NPC navigation remains valid.  
* All necessary clues are available.  
* The level remains able to complete in Solo Mode.  
* PvP synchronization supports the selected configuration.

Procedural variations are considered an advanced feature rather than a mandatory MVP requirement.

9. ### **Multiplayer Integration**

Physics, NPC behavior, and adaptive difficulty must remain consistent across all connected players.

The host is responsible for authoritative gameplay decisions involving:

* NPC state transitions.  
* Player detection and capture.  
* Shared physical door and puzzle states; individual clue knowledge and item ownership.  
* Stolen item collection.  
* Round deadline, individual objective results and abnormal match cancellation.  
* Selected difficulty configuration.  
* Reward validation.  
- NPC machine learning inference, if implemented, is executed by the host for gameplay-critical decisions.  
- Connected clients receive synchronized NPC states and relevant movement updates.  
- Difficulty is selected for the mission as a whole rather than independently for each player.  
- For future PvP balancing, any difficulty configuration is fixed for the whole round and shared by all players; no per-player advantage is introduced.  
- This ensures that all players encounter the same objectives, NPC conditions, and environmental rules.

  10. ### **Performance and Optimization**

The project targets smooth real-time gameplay on Windows PC.

The proposed performance target is 60 FPS on the selected test hardware.

Optimization strategies include:

* Using primitive colliders for common environmental objects.  
* Using physics layer masks to reduce unnecessary collision and raycast checks.  
* Limiting NPC perception checks to relevant nearby players.  
* Avoiding expensive path recalculations every rendered frame.  
* Using Unity's fixed physics timestep for physics simulation.  
* Performing machine learning inference at an appropriate decision interval rather than every rendered frame.  
* Using low-poly models and optimized lighting.  
* Profiling CPU, GPU, physics, and AI processing costs.

Physics simulation, rendering, networking, and AI decision-making should use appropriate update schedules.

Machine learning must not introduce unacceptable latency or frame-time spikes during active gameplay.

11. ### **Testing and Validation**

Each technical component must be evaluated through functional and performance testing.

| Test ID | System | Test Scenario | Expected Result |
| ----- | ----- | ----- | ----- |
| PHY-01 | Collision | The player walks into a wall or parked motorcycle. | The player cannot pass through the obstacle. |
| PHY-02 | Object Interaction | The player targets an item within 2.5 meters. | Interaction prompt appears when all conditions are valid. |
| PHY-03 | Raycasting | An obstacle blocks the target item. | Interaction is rejected. |
| VEC-01 | Distance Calculation | The player moves inside and outside the interaction range. | Interaction availability updates correctly. |
| VEC-02 | Field of View | The player stands behind an NPC outside its viewing angle. | NPC does not visually detect the player without another valid detection mechanism. |
| AI-01 | NPC Patrol | Parking Attendant follows assigned waypoints. | NPC completes the patrol route. |
| AI-02 | NPC Detection | Player enters the NPC field of view with clear visibility. | Detection state updates according to configured suspicion rules. |
| AI-03 | NPC Chase | NPC confirms theft and begins pursuit. | NPC navigates toward the player. |
| AI-04 | Individual Capture | NPC successfully catches the player. | Apply the proposed individual capture penalty without ending the PvP round; confirm valid chase, range and LOS. |
| AI-05 | Prankster Escape | Player approaches a Prankster under valid threat conditions. | Prankster escapes toward a safe location. |
| ML-01 | Learning Policy | Trained NPC is evaluated in previously unseen test layouts. | Model behavior is measured against the rule-based baseline. |
| ML-02 | Difficulty Adjustment | Player repeatedly completes missions successfully. | An appropriate higher difficulty tier may be selected. |
| ML-03 | Failure Adaptation | Player repeatedly fails missions. | Difficulty is reduced within allowed bounds or additional assistance is provided. |
| NET-01 | Multiplayer NPC State | Multiple players observe the same chasing NPC. | Clients receive consistent authoritative state updates. |
| NET-02 | Multiplayer Difficulty | Four players join a competitive PvP round. | All clients receive the same difficulty configuration. |

### 

12. ### **MVP Scope and Future Development**

To maintain project feasibility, the systems are divided into implementation priorities.

| Feature | Priority | Implementation Stage |
| ----- | ----- | ----- |
| 3D Player Movement | P0 | MVP |
| Collision Detection | P0 | MVP |
| Raycasting and Object Interaction | P0 | MVP |
| Vector-Based NPC Detection | P0 | MVP |
| NPC Patrol and Chase Using FSM | P0 | MVP |
| NPC Pathfinding Using NavMesh | P0 | MVP |
| Host-Authoritative NPC State | P0 | MVP |
| Fixed Round Difficulty Configuration | P0 | MVP |
| Performance-Based Difficulty Adjustment | P1 | Extended Version |
| Reflection-Based Environmental Puzzle | P2 | Extended Version |
| Reinforcement Learning-Based NPC | P2 | Research Extension |
| Machine Learning-Based Difficulty Prediction | P2 | Research Extension |
| Procedural Level Variations | P2 | Research Extension |

**Priority Definitions:**

* P0: Essential functionality required for the first playable version.  
* P1: Planned functionality after the core game is stable.  
* P2: Advanced research or optional enhancement.

  13. ### **Expected Outcomes**

- [ ] The integration of physics, collision detection, vector mathematics, and artificial intelligence aims to provide an interactive and technically meaningful gameplay experience.  
- [ ] The physics system supports environmental interactions and collision-based movement.  
- [ ] Vector mathematics enables spatial reasoning, object selection, NPC perception, and pursuit behavior.  
- [ ] Finite State Machines and navigation algorithms provide reliable baseline NPC intelligence.  
- [ ] Machine learning offers a potential extension for improving NPC decisions and selecting appropriate challenges based on player performance.  
- [ ] By combining these systems, Helmet Hustle aims to deliver a progressively challenging stealth-puzzle experience while demonstrating important concepts in game programming, artificial intelligence, and 3D game development.

11. ##  **Scoring and Progression**

    1. ## **Scoring System**

| Action | Proposed Reward |
| ----- | ----- |
| Discover a clue for objective access; no standalone reward | No separate MVP bonus |
| Solve an access puzzle; no standalone reward | No separate MVP bonus |
| Satisfy an objective at round resolution | Configured objective weight; 100 is a proposed example |
| Standalone assist bonus excluded from MVP | No separate MVP bonus |
| Standalone speed bonus excluded from MVP | No separate MVP bonus |

* Point values are configurable and subject to balancing.  
* Proposed scoring: evaluate each objective once from the final host snapshot; repeated pickup or theft never creates repeated reward credit.

  2. ### **Progression**

- [ ] The MVP contains Level 1 only; additional level progression is outside MVP scope.  
- [ ] The progression system records completed levels and earned points.

      3. ### **Cosmetic Shop**

- Players can spend earned points on character skins.

**Example cosmetic items:**

| Skin | Proposed Cost |
| ----- | ----- |
| Classic BK Student | Free |
| Rainy-Day Outfit | 150 points |
| Exam Week Survivor | 250 points |
| Legendary Lab Student | 400 points |

4. Cosmetics do not provide gameplay advantages.  
   5. No real-money purchases are planned.

12. ## **User Interface and User Experience**

    1. ## **Main Menu**

The main menu includes:

* Play Solo  
* Host PvP  
* Join PvP  
* Character Customization  
* Settings  
* Exit

  2. ### **In-Game HUD**

The game interface displays:

* Current objective.  
* Center crosshair.  
* Interaction prompts.  
* Current score.  
* Mission timer.  
* Collected clue notifications.  
* PvP player indicators when applicable.

  3. ### **NPC Dialogue Interface**

- [ ] When interacting with an NPC, a conversation panel appears.  
- [ ] The interface includes an NPC name, message history, text input field, and exit control.

      4. ### **Accessibility**

The design should support readable subtitles, adjustable mouse sensitivity, clear interaction indicators, and adjustable audio volume.

13. ## **Art and Audio Direction**

    1. ## **Visual Style**

- [ ] The game uses stylized, low-poly 3D graphics.  
- [ ] The visual direction emphasizes readability and familiar Vietnamese environments rather than photorealism.

      2. ### **Environmental Assets**

Important assets include:

* Motorcycle models.  
* Parking booth and barriers.  
* Helmets and raincoats.  
* Parking tickets and notice boards.  
* Convenience store shelves.  
* Rain and puddle effects.  
* Student character models.  
* NPC character models.

  3. ### **Audio Design**

The audio system includes:

* Campus background sounds.  
  * Motorcycle and traffic ambience.  
    * Footsteps.  
    * Object interaction effects.  
    * Puzzle completion sounds.  
    * NPC conversation feedback.  
    * Sunny or rainy ambience selected for Level 1 according to the round weather.  
    * Mission completion music.

14. ## **Technical Requirements**

    1. ## **Technology Stack**

| Component | Proposed Technology |
| ----- | ----- |
| Game Engine | Unity 6 |
| Programming Language | C\# |
| Rendering | Universal Render Pipeline |
| Physics | Unity 3D Physics |
| Character Movement | Unity CharacterController |
| NPC Navigation | Unity AI Navigation / NavMesh |
| Multiplayer | Netcode for GameObjects |
| Multiplayer Sessions | Unity Multiplayer Services |
| NPC Conversation | External LLM through a backend service |
| Target Platform | Windows PC |

    2. ### **Performance Targets**

- [ ] The proposed performance target is 60 FPS at 1920 × 1080 resolution on the selected test PCs.  
- [ ] Performance will be evaluated through CPU, GPU, and memory profiling.

      3. ### **Networking Targets**

- [ ] The system should support four simultaneous players in a single session.  
- [ ] Networking tests must verify movement, individual progress, item ownership transfers, collision, fixed deadlines and reset of held items when a client leaves.

      4. ### **Security and Reliability**

         * AI API credentials must not be stored in the distributed game client.  
         * Important mission actions must be validated by the host.  
         * AI-generated responses must not bypass puzzle logic.  
         * Multiplayer and AI errors must produce understandable fallback behavior.

15. ## **Minimum Viable Product (MVP)**

    1. ## **MVP Objective**

The MVP aims to validate whether the game can deliver a complete, enjoyable 3D puzzle experience while successfully demonstrating the required AI, networking, collision, and vector systems.

2. ### **MVP Scope**

**Must Have**

* Playable 3D first-person movement.  
* One complete Level 1 parking lot with multiple objective items, random sunny/rainy weather, competitive theft, a fixed round timer and client-leave item reset.  
* Collision detection.  
* Object inspection using raycasting.  
* Clue collection and puzzle-solving.  
* At least one functional AI-powered NPC conversation.  
* Basic NPC autonomous behavior.  
* Solo Mode.  
* Online PvP supporting up to four players.  
* Shared world state with individual objective progress and inventory.  
* Fixed-time round resolution and individual objective-based rewards.

**Should Have**

* Additional levels are future content outside the Level 1-only MVP.  
* Basic cosmetic shop.  
* Additional NPC conversations.  
* Improved Competitive item collection and theft between players.

**Could Have**

* Advanced mirror-reflection puzzle \[proposed P2, outside MVP\].  
* Additional character skins.  
* Dynamic dialogue variations.  
* More complex NPC behavior.  
* Expanded environmental effects.

  3. ### **MVP User Stories and Acceptance Criteria**

| ID | User Story | Acceptance Criteria | Priority |
| ----- | ----- | ----- | ----- |
| US-01 | As a player, I want to move around the 3D environment so that I can explore the map. | WASD and mouse controls work consistently. | P0 |
| US-02 | As a player, I want collisions with environmental objects so that movement feels realistic. | The player cannot pass through walls or motorcycles. | P0 |
| US-03 | As a player, I want to inspect nearby objects so that I can discover clues. | Looking at a valid object within 2.5 meters displays an interaction prompt. | P0 |
| US-04 | As a player, I want to collect clues so that I can progress through the investigation. | Individual clue discoveries are added to the mission journal. | P0 |
| US-05 | As a player, I want to talk to NPCs so that I can obtain useful information. | An NPC responds to valid text input and provides information relevant to its knowledge. | P0 |
| US-06 | As a player, I want to solve puzzles so that I can unlock restricted areas. | The correct solution updates the required mission state. | P0 |
| US-07 | As a player, I want to complete missions alone so that I do not need other players. | All Level 1 objectives can be completed in Solo Mode. | P0 |
| US-08 | As a player, I want to host a room so that my friends can join my game. | The host can create a room with a join code. | P0 |
| US-09 | As a player, I want to join my friend's room so that we can play together. | Up to four players can connect; a fifth player is rejected. | P0 |
| US-10 | As a PvP player, I want consistent world changes and individual objective progress so that competition uses valid item ownership. | World puzzle states are consistent; clue knowledge and objective progress remain individual under the proposed privacy rule. | P0 |
| US-11 | As a player, I want to earn points so that I feel rewarded for completing missions. | Final objective rewards are credited once per player and round; repeated pickup or theft does not farm points. | P0 |
| US-12 | As a player, I want to experience NPC movement so that the game world feels active. | An NPC follows its patrol route and responds to player detection. | P0 |
| US-13 | As a player, I want to unlock new levels so that I can experience additional challenges. | Future extension only: additional authored levels may be unlocked after they exist; no Level 2 unlock is required by the MVP. | P1 |
| US-14 | As a player, I want to purchase character skins with points so that I can customize my character. | Sufficient points allow a skin to be unlocked and equipped. | P1 |
| US-15 | As a player, I want to solve an environmental reflection puzzle so that I can use spatial reasoning. | The reflected beam reaches the target only when correctly aligned. | P2 |

**Priority Definition**

* P0: Essential MVP functionality.  
* P1: Planned post-MVP extension; not required for the first playable version.  
* P2: Optional enhancement.

## 

16. ### **Risks, impact and mitigation**

| Risk | Impact | Mitigation |
| ----- | ----- | ----- |
| Multiplayer synchronization bugs | Inconsistent game states | Implement networking early and test multiple clients |
| Unreliable AI responses | Confusing or incorrect clues | Constrain NPC knowledge and validate gameplay outcomes |
| AI service failure | NPC conversation unavailable | Provide deterministic fallback dialogue |
| Excessive development scope | Incomplete final submission | Prioritize one complete level before expanding |
| Poor 3D performance | Low frame rate | Use low-poly assets and profile early |
| Solo puzzles requiring multiple players | Unplayable single-player mode | Design alternative sequential interactions |

17. ### **Definition of Done**

The MVP is considered complete when:

1. A Windows PC build launches and loads Level 1\.  
2. The player can navigate the 3D environment with functioning collision.  
3. The player can inspect objects, discover personal clues and obtain items needed for multiple objectives.  
4. An AI-powered NPC can answer relevant questions, with fallback behavior available.  
5. The player can solve required access puzzles and steal helmet, raincoat, mirror and other configured objective items.  
6. Solo Mode can be completed independently.  
7. A multiplayer room can be created and joined by up to four players.  
8. All players receive identical objective definitions; the host maintains consistent world state and separate player progress.  
9. The round continues after early objective completion, ends at timeout, and displays correct individual objective rewards.  
10. The final build passes the agreed functional and PvP tests, including theft races, fixed-time endings, client-leave item reset, synchronized weather and once-only objective rewards.

# **18 Revised PvP Rules and Design Decisions**

**Revision date: October 19, 2026\. Status: revised design draft.** This section records the user's confirmed changes and separates additional proposals from approved requirements. It replaces the legacy co-op and exit-based interpretation of the original main-loop illustration. All systems described here are design requirements or proposals; they are not claims of implemented or tested functionality.

## **18.1 Confirmed design decisions**

The player steals other people's belongings. Objective categories include helmets, raincoats, side mirrors and other authored items. Online multiplayer is competitive PvP for two to four players: participants receive identical objective lists, may steal from each other and avoid NPCs. Objectives do not form a shared team completion bar.

**The round always ends when its fixed timer expires.** Satisfying every objective early does not end the round. Players continue competing and protecting their items until timeout. Reaching an exit is not required. Rewards are based on objectives. The MVP contains Level 1 only, with randomly selected sunny or rainy weather; Level 2 and its unlock are not MVP completion criteria.

When a client leaves, objective items currently held by that player return to their original locations and the remaining players continue. A departing player's objective definition is not a physical object: reset the held items, not the entire match.

## **18.2 Proposed rules pending approval**

**A01 Objective scoring:** possession objectives are evaluated from the host's final snapshot. Losing a required item makes that objective incomplete again. During play, the HUD shows provisional progress and score; the saved reward is credited only once after round resolution. This reversible possession rule is a proposal, not a previously approved user decision.

Proposed formula: Score(player) \= sum of ObjectiveWeight multiplied by 1 when its final condition is satisfied, otherwise 0\. A sample set gives 100 points each for possessing a helmet, raincoat and mirror. These weights are examples for playtesting. Duplicate items do not duplicate an objective reward. Separate clue/puzzle objectives, if authored later, must specify their own one-time completion conditions.

Example: A holds all three categories and provisionally has 300 points. B steals A's raincoat; A now provisionally has 200 and B's result follows B's inventory. Exchanging the same item repeatedly never generates transfer bonuses. There are no standalone assist, speed or pickup bonuses in the proposed MVP scoring model. Partial completion still earns the valid objective rewards at timeout.

**A02 Capture:** proposed PvP behavior returns the captured player's held items to their home locations, applies a configurable respawn delay and allows the round to continue. Detection alone is not capture. Capture requires the NPC to be chasing, within range and unobstructed, with host confirmation. Delay, spawn protection and Solo consequences remain to be approved; no numerical penalty is asserted as balanced.

**A03 Pickpocket:** proposed interaction requires proximity, line of sight and a position behind the victim while holding E for a configured duration. Cancel if distance, facing, visibility, item revision, player status or deadline becomes invalid. Illustrative values are 1.5 metres and 1.2 seconds, pending playtesting. The host transfers one eligible item only after continuously valid conditions and a final validation.

**A04 Item supply and capacity:** supply, duplicate limits and inventory capacity remain configurable. Four inventory slots and two instances of each of the three core item categories in a four-player round are initial proposals, not approved balance. Limited supply creates intentional competition; all players need not complete every objective for the timer to finish.

**A05 Results and privacy:** propose equal rank for equal objective scores, individual clue journals and a results-only public scoreboard. Do not silently add time-based tie breakers or expose an opponent's full inventory through network data. Specify any publicly visible carried-item cues in the final interaction design.

**A06 Weather:** propose that the host selects Sunny or Rainy once before the round and synchronizes the same configuration to all clients. A 50/50 distribution is an initial example. P0 changes presentation and audio only; visibility, hearing and movement modifiers are future balance decisions.

**A07 Solo:** all required access puzzles must be solvable by one player. Reusing the timed-round model in Solo is proposed. The old immediate-failure capture rule and the proposed respawn rule must not both be treated as approved Solo behavior; select and document one before implementation.

**A08 Reflection scope:** propose one consistent P2 classification outside the MVP. The original priority table said P1 while Could Have and US-15 indicated optional/P2 scope. The table is aligned to P2 in this draft for review; this is not a claim of explicit user approval. NPC FOV and interaction raycasting already provide vector-mathematics applications for the MVP.

## **18.3 Shared world and individual state**

The host controls round phase, deadline, weather, physical item locations and holders, NPC state, physical doors/lockers and final results. Each player has separate inventory and objective progress. Private clue knowledge is proposed; opening a shared door does not automatically copy the solver's journal to opponents.

Minimum item fields: ItemId, ItemType, HomeSpawnId, HolderPlayerId, State and Revision. Each physical item has exactly one holder or exists in the world. Gameplay possession is separate from NetworkObject ownership; carrying an item does not grant the client authority to write rewards or the world item registry.

Every interaction is a command containing the match, request, actor, target item and expected item revision. The host validates membership, round phase/deadline, player status, range, line of sight, availability and capacity. Validation and ownership transfer occur in one serialized step. Update both inventories and the item's revision before publishing the accepted state.

Two simultaneous pickup attempts produce one accepted holder. Stale or duplicate requests cannot grant another copy. A host-ordered command queue provides consistent arbitration but does not remove all latency advantages of a player-hosted game; strict ranked fairness is not claimed.

## **18.4 Client departure and round resolution**

On client departure, cancel that player's pending interactions and reset only items whose current HolderPlayerId matches that player. Use each item's HomeSpawnId; if blocked, use an authored reachable alternate point in the same area. Do not reclaim an item already stolen by a remaining player, reset shared puzzle progress or duplicate the item during respawn. The timer remains unchanged.

MVP host loss remains an abnormal session-ending case with an explanatory message. Continuing after host loss would require transfer of the actual gameplay state, not merely a change of room ownership. Reconnection during an active MVP round is not required; no previously held inventory may be restored after its items have already returned to the world.

Proposed lifecycle: Waiting, Countdown, Playing, Resolving, Results; Aborted is separate. The host sets one EndTime. At timeout it rejects further state-changing commands, freezes the snapshot, evaluates objectives and publishes results once. An interaction begun before the deadline but completed after it is not accepted.

Persist reward credit with the stable pair MatchId and PlayerId. Store the balance change and claimed-result marker together using recoverable persistence; an in-memory set alone does not prevent duplicate credit after restarting. Disconnect and transfer events near timeout require explicit ordering tests.

## **18.5 Puzzle and clue algorithms**

Use authored puzzle templates with deterministic facts and configurable round parameters. Example only: a sign defines the order row, ticket slot, hook; the ticket gives row 4 and slot 2; the attendant knows hook 7\. The resulting code is 427\. It is not an implemented or permanently fixed game code.

Generate the answer first, then derive all canonical clues from the same parameters. Represent prerequisites with an AND/OR dependency graph. Topological validation detects circular dependencies. For a three-digit locker, evaluate at most 1,000 candidates against the clues and require exactly one solution; reject invalid configurations and use a known valid fallback.

Bounded state search can check combinations of known facts, opened locks and available items. Check physical access to clue interaction points and items against the authored map and navigation data. An acyclic graph or a NavMesh route alone does not prove completion within the time limit; solo playtests in both weather settings remain required.

Give helmet, raincoat and mirror objectives different authored access challenges. A shared locker opened by one player can become an opportunity for opponents; if each player must personally solve a puzzle, define a separate individual condition rather than relying only on a global open-door flag. Never broadcast a hidden answer or a seed that reveals it; keep public weather randomness separate from puzzle secrets.

## **18.6 NPC perception and conversation algorithms**

Use a finite-state machine: Patrol, Suspicious, Investigate, Chase, Search, Return to Patrol. Visual detection requires distance within range, dot(forward, directionToPlayer) at least cos(FOV/2), and unobstructed line of sight. Maintain suspicion and last-seen position per player. Suspicion must follow observed theft or other valid evidence, not secret inventory access.

When sight is lost, investigate the last confirmed position rather than tracking the player's current transform through walls. Witness alerts report valid observed evidence. NavMeshAgent handles navigation; schedule perception and path refreshes based on measured cost and meaningful target changes.

Dialogue flow: player text, bounded intent classification, NPC/player eligibility checks, selection of permitted canonical facts, optional LLM phrasing, validation, then presentation and individual journal update. Attendants, witnesses and clerks have different fact scopes. Important numbers, locations and clue order are rendered from trusted game data or fixed templates.

Valid JSON does not prove factual correctness. The language model cannot authorize inventory, puzzle, score or capture changes. Invalid responses, timeouts or outages use authored fallback dialogue containing only the same permitted facts. Conversation and pause menus do not freeze the PvP timer or NPCs. Provider credentials remain on the backend. Trained ML NPCs, learned difficulty prediction and procedural maps remain optional P2 research.

## **18.7 Updated acceptance criteria**

**US-16:** completing every objective early leaves the round Playing until timeout. **US-17:** two players collecting or stealing one item yield one authoritative holder. **US-18:** departing-client items return to their home locations while the round and remaining ownership continue.

**US-19:** repeated theft does not farm objective rewards; final rewards are credited once. **US-20:** all players observe the same Sunny/Rainy configuration and deadline. **US-21:** a configured objective set includes helmet, raincoat and mirror challenges. **US-22:** dialogue failure leaves mandatory clues available through deterministic fallback. **US-23:** the Windows MVP loads Level 1 and requires no Level 2 unlock.

Additional tests must cover capture through a wall being rejected; lost-sight searches without hidden tracking; theft interrupted by capture or disconnect; item transfer racing with disconnect; commands completing at the deadline; partial objectives and ties; no timer pause while UI is open; malformed or invented AI facts; replayed result claims; and valid solo puzzle access. These are planned acceptance tests, not executed results.

## **18.8 Revision and approval record**

User-confirmed changes: theft premise, multiple objective categories, competitive multiplayer, stealing between players, fixed-time ending despite early completion, departure item return with continued play, objective-based rewards, Level 1-only MVP, and random sun/rain.

Proposals pending review: final-possession scoring, reversible progress, capture/respawn details, pickpocket interaction, capacity and supply, private clue journals, tie handling, weather timing/effects, Solo alignment and unified P2 reflection. All example numbers remain tunable. No source code, package, scene or prefab was changed by this document revision; no gameplay, network, AI or performance test result is claimed.