# Project-Soup handoff

Updated 2027-01-01, for a new chat that has not seen the earlier work.

## Where things stand

- First-person soup shop game in a village. The shop is called **Soup Valley**. Unity 6000.7.0f1, URP. Main scene: `Assets/Scenes/Village.unity`.
- Branch `URP/Level_Design` (main branch is `main`). The last commit is `10691ba` "Add soup unlocking with XP, specific orders, mill repair and storage racks".
- **Everything after that commit is not committed:** the story opening, the radio tutorial, the voice, sounds and music. Check `git status`. The user has not asked for a commit yet.
- The full loop is playable: fetch water, harvest, cut or grind, cook, fill, cap, store or serve, get paid and XP, unlock more soups.
- The game starts with only Red Lantern on the menu and a broken mill.
- The game now opens with the burning village, the player waking up in a cabin, and Stephen on the radio teaching the first soup. See "Story and opening".
- No code is in progress. The user is playing it themselves and sends feedback.

## How the user wants to work

- The user describes the gameplay; build exactly that, at that size. No extra options, generality or future-proofing.
- A description or an idea is not a work order. Say whether it works and what will happen, then wait for a go.
- Mention problems you notice in a line or two. Do not fix them uninvited.
- If a request is ambiguous, ask one short question.
- If something breaks saves, orphans data or needs manual steps, say so before doing it.
- Commit or push only when asked. The user writes English and Hinglish; answer in the language they use, in simple words.
- Do not make recordings unless asked. The user stopped the last one and prefers to play the game themselves.

## The game now

1. **Water:** the pot starts empty. Pick up the water bucket by the stove, fill it at the river about 16 m in front of the shop, and pour it into the pot. Every soup needs a new bucket.
2. **Harvest:** pick up the vegetable basket (`Bucket`), put it down near plants, pick vegetables by hand and put them in. It holds 12.
3. **Cut:** put vegetables on the long table or the cutting board, pick up the knife. One click per cut; 3 cuts make 4 pieces.
4. **Grind:** rice cannot be cut. It must go through the grain mill under the canvas beside the shop. The mill is broken at the start, and the player pays $150 to repair it. Corn can be ground or cut. The mill holds 6 of one crop, never rice and corn together, and takes 3 s for each. Powder comes out in small sacks, with room for 6 on the ground.
5. **Cook:** put the ingredients in the pot one by one. When a recipe is complete it cooks for 15 s and gives 4 bowls.
6. **Serve:** take a bowl from the racks on the back wall, fill it, put a cap on it. Give it to the customer who wants that soup, or put it on the shelf of the serving window, where the nearest waiting customer who wants it takes it. They pay and carry it home.
7. **Store:** packed bowls can be kept on the two empty racks (`Storage Rack 2` and `3`), in stacks of 3, or 2 on the top shelf: 55 on a rack. Any bowl can be taken out of a stack, and the ones above it come down.
8. **Unlock:** every bowl sold gives 10 XP. Use the menu board on the front of the shop to open the panel, and unlock a soup with a high enough level and money.

The player holds one thing at a time.

| Input | Action |
|---|---|
| WASD, mouse, Shift, Space | Move, look, sprint, jump |
| Left mouse or E (gamepad X or Y) | Use what is in the middle of the view, or hit the villager there |
| Right mouse, G or right trigger | Throw what is in hand. A full water bucket loses its water |

| Soup | Asset in `Assets/Recipes` | Ingredients | Price | Level | Unlock | Cap |
|---|---|---|---|---|---|---|
| Red Lantern | `TomatoSoup` | 3 tomatoes | $10 | 1 | from the start | red |
| Settler's Comfort | `PotatoSoup` | 3 potatoes | $12 | 2 | $50 | blue |
| Golden Trail Chowder | `CornChowder` | 2 corn, 1 potato | $18 | 3 | $90 | yellow |
| Garden Gate | `CabbageTomatoSoup` | 2 cabbages, 2 tomatoes | $22 | 4 | $140 | green |
| Miller's Congee | `RiceCongee` | 3 rice, 1 cabbage | $24 | 5 | $200 and the mill | white |
| The Frontier Five | `VillageSpecial` | 1 of each of the five crops | $40 | 6 | $300 and the mill | purple |

- The user chose XP level plus cash for unlocking, and that the two rice soups stay locked while the mill is broken. Claude chose the numbers (levels, costs, 10 XP, $150 for the mill); the user has not confirmed them.
- Level 2 takes 80 XP, and every next level 40 more than the one before. That is 8, 20, 36, 56 and 80 bowls in all.
- The caps do not have the colours of the soups, because those look alike in the shade of the shop.

- The currency is `$`, not coins. Customers served in the first third of their wait tip $3.
- The pot refuses an ingredient that cannot lead to a soup on the menu.
- Every customer wants one specific soup from the unlocked ones, shown in the bubble and the hint, and takes no other.
- Up to 3 customers wait outside at the serving window.
- 14 villagers roam the paths and avoid each other. A villager who is hit, by hand or by a thrown item, becomes a ragdoll, gets up and runs home. A customer who is hit leaves without buying.
- The item you look at gets a solid white outline.

## The shop

- `Assets/Prefabs/Village/SoupShop.prefab`: a wooden frontier store from the user's blueprint, 1.6 times its size. In its local space the front is +z, and a person outside facing the shop sees +x on their left.
- **One working pot.** `Broken Pot 1` and `Broken Pot 2` are only for show, with no fire under them. This was the user's choice for now.
- The old kitchen items (lanterns, counter, seats, chopsticks, steamer, jar, shelf, vases) are switched off in the prefab, not deleted.
- The shop sign and the menu board with the six names are painted in one picture, `Assets/Textures/Village/FrontierSigns.png`. Next to the board's rows it has the same rows with a padlock, for locked soups. Changing a recipe's title does not change the board.
- `Menu Board` is an object of its own, with a child `Locked Row 1` to `6` that is switched off when that soup is unlocked.
- `Grain Mill` (working) is switched off and `Broken Grain Mill` is on. Repairing swaps them.

## The UI

- The user wants the screen clean, with rounded shapes in the colours of the shop, and nothing that looks generic or AI-made. The first version, plain cream cards with a progress bar, was rejected for that reason. The user approved the current look from a mock-up.
- Only the aim dot is always visible. These fade in when needed:
  - **Hint** under the dot: the key and a short text, without a box.
  - **Pot board** at the top: pictures of the ingredients (faint until added), a clock while cooking, then the bowls that are left.
  - **Price tag** in the top left corner: the total for 3 s after a sale, with "+$" floating up. Below it is the **XP meter**: a star with the level, and a bar.
- **Unlock panel** (`Menu` in the HUD prefab): opens from the menu board. The player stands still and the mouse is free, but the game goes on. X, Esc or gamepad B closes it. It has its own Event System.
- `Assets/UI/HUD.prefab`, run by `Player/PlayerHud.cs`. The texts come from `IUsable.Hint`, and those for plants from `FirstPersonHands`.
- The board has 5 places, so a recipe with more than 5 ingredients or bowls does not fit.
- The vegetable and bowl pictures were rendered from the game's models. If a model changes, its picture must be made again.
- Font: Zilla Slab Bold, SIL Open Font License (`Assets/UI/OFL.txt`). The font asset only has basic Latin characters.

## Where the code is (`Assets/Scripts`)

| File | What it does |
|---|---|
| `Player/FirstPersonHands.cs` | Hands and every player action. The knife's place in the hand is set in the Inspector with `knifeInHandPosition` and `knifeInHandRotation` |
| `Player/Grip.cs` | How fingers close around each kind of item |
| `Player/IUsable.cs` | Interface for things the player can look at and use, with the hint text |
| `Player/PlayerHud.cs` | The UI |
| `Player/MenuPanel.cs`, `Player/XpMeter.cs` | The unlock panel, and the star with the XP bar |
| `Plant.cs`, `TomatoPlant.cs`, `CropPlant.cs` | Pickable plants. `CropPlant` finds the potatoes, cobs, cabbage heads and rice tufts inside the crop mesh |
| `Vegetable.cs`, `MeshCutter.cs` | A picked vegetable, and cutting it |
| `Soup/` | `Bucket`, `Worktop`, `Knife`, `SoupPot`, `SoupRecipe`, `BowlStack`, `SoupBowl`, `CapStack`, `Thrown`, `Placing` (finds free room, so that items never overlap), `WindowShelf`, `GrainMill`, `BrokenMill` (the repair), `WaterBucket` (a `Bucket`), `River`, `SoupMenu` (XP, levels, what is unlocked), `StorageRack` |
| `Characters/Villager.cs` | Base for all villagers. `Roamer` strolls, `Customer` buys soup |
| `Characters/Legs.cs`, `Ragdoll.cs`, `CharacterRig.cs` | Walking with planted feet, physics when hit, the skeleton |
| `Characters/CustomerSpawner.cs` | Sends customers and roaming villagers |
| `Motion.cs`, `Wobble.cs` | Springy motion |
| `OutlineFeature.cs` | Ink lines, the white hover outline (`Hovered`) and the golden pulsing one of the tutorial (`Marked`) |
| `GameSounds.cs` | Effects, footsteps, pot, mill, river, birds and music, and how they get softer while somebody talks. On the object `Sounds` |
| `Story/Opening.cs` | The whole opening: waking up, the radio call, and the 18 tutorial steps (the `Goal` enum) |
| `Story/BurningVillage.cs`, `FallingHouse.cs`, `Fleer.cs` | The fire scene. The village is put back afterwards |
| `Story/StoryVoice.cs` | Plays spoken lines one by one, with subtitles |
| `Story/Collector.cs` | The Collector's visit, test version |
| `Story/Radio.cs`, `CabinDoor.cs`, `ItemMark.cs` | The radio and its static, the cabin door, and the arrow over the item that is needed |

- **Recipes:** `Assets/Recipes/*.asset`, with the level, cost, cap colour and the picture for the customer's bubble (`Assets/Textures/Village/Order*.png`). A new one must also be added to `Pot` and `Menu Board` in `Assets/Prefabs/Village/SoupShop.prefab`, and needs a row on the painted board and in the panel, which both have six.
- **Crop prefabs:** `Assets/Prefabs/Valley/{Potato,Corn,Cabbage,Rice}1` to `3`.
- **Vegetables per plant:** 4 potatoes, 2 corn, 1 cabbage, 8 rice.
- **Layers:** villagers are on layer 2 (Ignore Raycast), the player on layer 6 (Player).

## Things to know before changing code

- `VillageGenerator` replaces everything it generated before. Do not run Generate without asking.
- `CropPlant` finds vegetables by the part of the crop texture they use. Changing that texture layout or the crop meshes breaks picking.
- Crop shapes are cached per mesh, because there are 1,914 plants. Keep that when editing `CropPlant`.
- Picked crops and cut faces have their own materials (`PickedCrops`, `PickedRice`, `PotatoCut`, `CornCut`, `CabbageCut`) so that they keep their colour in the shop's shade.
- `River` is a child of the `Water` object in the Village scene, with its own collider. The collider is only on while the player carries the water bucket, so that it does not block picking rice.
- The ends of the pot handles sit just inside the pot's wall. Deeper, and the ink lines show through on the inside.
- Every vegetable's aim collider is 0.1 on purpose. A bigger one on rice blocked the potato behind it.

## Story and opening (built)

**The user's plot:**

- The game opens with a burning village. It cuts to the player waking up in a small wooden house near a river, without memory.
- An unknown person on an old radio guides them to an abandoned soup shop. A deadly disease spreads through the valley, and special soups cure it.
- As the business grows the village comes alive, and strange visitors appear: aliens, mythical creatures, beings from other worlds.
- The Collector comes down from the sky. The village is under an ancient curse, and he wants a massive amount of money before a deadline, or everyone dies and the village burns again.
- The player expands to an automated soup factory to pay him, and grows curious about the radio voice.
- The voice turns out to have a dark connection to the Collector and the first disaster.

Only the opening, the first lesson and a test version of the Collector's visit are built. The visitors, the money he wants, the deadline and the truth about the voice are not.

**The Collector, test version** (object `Collector` in the Village scene, `Story/Collector.cs`): press K in the editor. A rainstorm gathers in 3 s (`Weather.Summon`), he drops out of the sky onto one knee with a bolt of lightning, thunder, smoke and a shaking view, stands up, says his 6 lines in anger, leaps up again and the storm passes, about 51 s. He is a random villager (`looks` = 1) until the user chooses a character. What really makes him come is not decided. Test it with `Story` switched off: with the story on, Stephen's lines cut his off. K only works when the Game window has the focus.

**What happens now** (object `Story` in the Village scene; switch it off to start right at the shop):

1. **The fire:** about 27 s, with houses falling, people fleeing and a sudden cut to black.
2. **Waking up:** about 30 s. In the dark the river, birds, radio static and a muffled voice come in, like in a dream. The eyes open blurry and fall shut, the player tries to get up, sinks back, sits up, looks around and stands facing the door. Sight and sound get clearer on the way.
3. **The call:** the voice looks for anybody in the village. It does not know the player is there. Its 5 lines repeat until the player picks up the radio. Its name in the subtitles is "Voice".
4. **The talk:** he is surprised that somebody answers. He is called "Radio" until he says "My name is Stephen. You can trust me.", and "Stephen" from then on.
5. **The door** of the cabin stays closed until he has said to go out. Then the player opens it with E.
6. **The lesson:** 18 steps with one action each, from walking to the shop to selling the first bowl. He speaks first, then the task and the arrow appear, and 1.3 s of quiet follows each step. The arrow is seen through walls and follows what the player holds, also for the second and third tomato. "Put the bucket down" and "Wait for the soup" have no arrow on purpose.
7. No customers come until the first soup is cooking.

**What the user asked for and why it is like this:** waking up must feel like a person waking, not a camera move to the radio. Instructions must never come together, and need natural pauses. The radio voice must not know the player until they answer. The ambience must feel like ambience and not like noise: single bird calls with silence in between, and a soft river that is only heard nearby.

**Voice and sound:**

- All lines are in `Voice Lines.md`, with the emotion tags and where each one goes. The clips are in `Assets/Audio/Story/Voices`.
- Made with the user's own ElevenLabs account: model `eleven_v4`, voice ID `DQ5vj73nMrPY3wKAe5LF`. Sounds: `eleven_text_to_sound_v2`. Music: `music_v1`.
- The key is in the Windows user variable `ELEVENLABS_API_KEY`. Read it from there, never print it, and never ask the user to paste it. It cannot read the balance.
- The user has about 20,000 credits for all voice, music and sounds of this project, and wants them used sparingly. About 7,260 are used. The music part of that, 3,410, is an estimate.
- Voice clips are levelled to about -18 or -19 LUFS. Do the same with new ones. The Collector is at -16.5, with more bass and a short echo.
- The storm sounds (`Assets/Audio/Weather`) are made with ElevenLabs too. The old ones were louder than the voices, and the user could not hear anything. Rain is at -20 LUFS, wind at -22, thunder at -12 to -20, and `Weather` turns them down to 30% while somebody talks. Sunny, mild rain, snow and snowfall have their own soft loops, played by `Weather` and silent until the player wakes up.
- Music: `GameSounds` plays `ValleyMusic` in the sun, `RainMusic` in rain and storms, `WinterMusic` in snow, and fades between them. The user wants it very soft so that it never irritates: volume 0.15, and 0.05 while somebody talks. The two new ones are 60 s of music and 20 s of silence.
- The weather runs by itself: sunny, rainy, winter, 15 minutes each, and every game starts sunny. To see one kind at once, change `Test Weather` on the `Weather` object.
- 9 radio clips are not used any more: `Radio_01` to `04`, `07_Water`, `09_Tomato`, `10_Cut`, `11_FillPot` and `13_Bowl`. `RadioCall.wav` is not used either. They are still in the project.
- The five cries in the fire (`Cry_01` to `05`) each have their own voice. Claude picked them from ElevenLabs' standard voices, as the user asked; the IDs are in `Voice Lines.md`.
- The Collector gets voice ID `GDuNkpe7ZaGP7qw6qZf6`, chosen by the user. His 6 lines are `Collector_01` to `06`.
- Customers have no voice. The user decided this.
- Claude cannot hear the sounds, only measure them. Say so.

## Known issues, not fixed

- There is no save system, so the whole opening plays every time, without a way to skip it. Money, XP, unlocked soups and the mill also start over.
- The arrow is not shown when the item is outside the view; nothing points to the side.
- ElevenLabs: the free plan asks for credit in the game and does not allow music downloads. Check the plan before a release.
- With more soups unlocked, 60 to 100 s may be too short for a customer, because there is only one pot. Not tried yet.
- Nothing in the game tells which cap belongs to which soup. Claude offered to show the cap in the unlock panel.
- The caps in the cap stacks are all red. A cap gets its colour when it is put on.
- On a full rack not every bowl can be aimed at from one place.
- The build settings list only `SampleScene`, not `Village`. This must change before making a build.
- Customers wait if the player stands in their path.
- The player can only see their money for 3 s after a sale.
- Until a recipe is complete, the pot board shows the first one that fits. One tomato shows Red Lantern.
- A filled bowl can only be put down on the window shelf or a storage rack, and only with a cap on.
- Nothing shows how much is in the mill, except the hint when you look at it.
- There is no hint for putting a bucket down, on purpose: it would be visible almost all the time.
- From some angles a faint dotted ink line shows on the side of a pot.
- A porch post hides part of the menu board from straight in front of the shop.
- Picked crops do not grow back.
- In one early throw test two throws missed, and the cause was not found. The final test hit 12 of 12.

## What was tested

- Passed in Play Mode with a simulated gamepad, with 0 errors in the Console: picking and cutting, all six soups (before the mill and the water were added), throwing, ragdolls, the mill, the water bucket, the window shelf, and every part of the UI at 1920x1080.
- Since the mill and the water were added, Red Lantern was cooked and served from river to bowl. Garden Gate was cooked with the pot already filled, and Miller's Congee and Golden Trail Chowder were started with powder before water was needed.
- On 2027-01-01, also in Play Mode with simulated input and 0 errors: the unlock panel with gamepad and mouse, orders (right and wrong soup, by hand and from the window shelf), the mill from repair to ground rice, the racks (stacking, taking the lowest bowl, full), and the cap colours.
- The player got stuck on both bridges, because the check for deep water looked through the gaps between the planks. Fixed in `FirstPersonPlayer.CanStand`; 8 of 8 crossings work at walking speed, and the river still stops the player. Running over the bridge was not tested.
- The first version of the radio lesson, with 10 steps, was played by script from the fire to the first sale.
- The present version was played by script from the fire to walking out of the cabin door, and an earlier run got as far as pouring the water into the pot. **The steps after that, from putting the bucket down to selling the bowl, were not tested since there are 18 steps.** The golden line was not seen on screen yet, only the white one.
- The wider letter spacing (6 for outlined text, 2 for the rest) was seen on subtitles, hints and the task card, not in the unlock panel.
- Not tested: playing from level 1 to 6 by hand, a real mouse and keyboard, other screen shapes, or a build.

## Plan agreed with the user

1. Playable loop: **done**.
2. Five crops and six soups: **done**. Still to do in this stage:
   - Crops regrow after 2 to 4 minutes.
   - Customers order a specific soup: **done**.
   - Recipes are unlocked with XP and money: **done**, the numbers still need playing.
3. Bulk orders from hill villages, with hand-packed boxes and a delivery cart.
4. Conveyor factory on the player's land, snapped to a grid: storage crate, chopper, auto-cooker, packer (10 bowls per box) and belts.
5. Saving and balancing.

The earlier plan also had a cheap "mixed soup" for unknown mixes. It was left out because the pot now refuses those mixes.

The story came up after this plan. Its opening is **done**; the rest of the plot has no place in the plan yet.

This is a plan, not permission to start. Ask the user which part they want next.

## Working with the Unity Editor

Run `unity command` from inside this project folder. The user's other project, `G:\Project - Mosquito Killer`, may be open in Unity too and must not be touched.

```bash
unity command editor status
unity command editor set_auto_tick --enabled true      # while testing
unity command script recompile --wait </dev/null
unity command editor.playmode start
unity command script eval --file <test.cs> --timeout 110
unity command console get --level error
unity command editor.playmode stop
unity command editor set_auto_tick --enabled false     # when finished
```

- In eval scripts, the timeout in `Wait.Until(condition, timeout)` is in milliseconds.
- Keep test scripts outside `Assets/`.
- After a recompile, wait until `unity command editor status` says `status: ready`. The first compile of a session can take over a minute.
- A recording with `AudioRenderer` takes the sound away from the speakers. If one is stopped halfway, call `AudioRenderer.Stop()`, or the user hears nothing in the game.
- `Opening` runs before other scripts (order -100), so its `Awake` comes before theirs.
- Take pictures in Play Mode. Pictures taken in Edit Mode can be out of date.
- If a script file cannot be overwritten because another program has it open, write the new version to the project's `Temp` folder and move it over the old file.
- Scripts of the last session are in `C:\Users\vdhir\AppData\Local\Temp\claude\s\165911339373\scratchpad` and may be deleted at any time. Useful ones: `paint2.py` (the signs), `art.py` with `mock.py` (the UI pictures), `ui2.cs` (rebuilds the HUD prefab), `uit3.cs` and `uit4.cs` (UI tests), `watert.cs` (river to bowl), `grind.cs` (the mill).
- Older test scripts are in `C:\Users\vdhir\AppData\Local\Temp\claude\s\361607560716\scratchpad` and may be deleted at any time. Useful ones: `step1.cs`, `step2.cs`, `step3.cs` (the loop), `alone.cs` (each crop), `soups.cs` (all recipes), `toss.cs` (throwing), `cust.cs` (customers).
- The skills `unity-pipeline` (Editor control) and `game-character-motion` (character animation) are installed on this computer.
