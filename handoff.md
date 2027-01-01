# Project-Soup handoff

Updated 2027-01-01, for a new chat that has not seen the earlier work.

## Where things stand

- First-person soup shop game in a village. The shop is called **Soup Valley**. Unity 6000.7.0f1, URP. Main scene: `Assets/Scenes/Village.unity`.
- Branch `URP/Level_Design` (main branch is `main`). The last commit at the time of writing is `a3fb65a` "Add grain mill, river water, painted UI and Soup Valley signs". The work of 2027-01-01 (broken mill and repair, XP and unlocking, specific orders, storage racks, cap colours, bridge fix) came after it; check `git status` to see if it is committed.
- The full loop is playable: fetch water, harvest, cut or grind, cook, fill, cap, store or serve, get paid and XP, unlock more soups.
- The game starts with only Red Lantern on the menu and a broken mill.
- No code is in progress. The user is deciding the story and how the game starts; see "Story and opening". The story is only discussed, nothing of it is built.

## How the user wants to work

- The user describes the gameplay; build exactly that, at that size. No extra options, generality or future-proofing.
- A description or an idea is not a work order. Say whether it works and what will happen, then wait for a go.
- Mention problems you notice in a line or two. Do not fix them uninvited.
- If a request is ambiguous, ask one short question.
- If something breaks saves, orphans data or needs manual steps, say so before doing it.
- Commit or push only when asked. The user writes English and Hinglish.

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
| `OutlineFeature.cs` | Ink lines and the white hover outline |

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

## Story and opening (being discussed, nothing built)

**The user's idea:**

- The screen starts with the village burning and dead people everywhere.
- It flashes to the player waking up. Where and how is not decided.
- A voice-over narrates the game and guides the player in what to do.
- The soup is made to cure a deadly virus, "or something like that".

**Where it stands:** the user is asking ChatGPT for three story directions, with a prompt that holds only the idea above. They will bring the answer later. Then help them see which parts fit this game.

**Claude's suggestions, which the user has not accepted or rejected:**

- The burning village is a future to prevent. It burned because people set fire to the houses to stop the virus.
- The fire cuts to the fire under the pot, and the player wakes up on the shop floor with the village alive outside.
- The voice is the grandmother who owned the shop, and who turns out to be the first victim. Other options: the pot itself, or the player from the future.
- Only the opening is dark. The game stays cozy, with some dread behind it.
- The first soup is made without time pressure. The player then turns a CLOSED sign to OPEN, and only then do customers come.
- Only Red Lantern is available at first; the other soups are bought.

**Open questions:** is the burning village the future or the past, who is the voice, why is a cure sold for money, and how does hitting villagers fit a story about saving them.

## Known issues, not fixed

- There is no opening: the first customer sets off as soon as the scene starts and waits only 60 to 100 s, so a new player will probably lose the first customers.
- There is no save system, so an opening would play every time, and money, XP, unlocked soups and the mill start over every time.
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

The story and the opening came up after this plan and have no place in it yet.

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
- Take pictures in Play Mode. Pictures taken in Edit Mode can be out of date.
- If a script file cannot be overwritten because another program has it open, write the new version to the project's `Temp` folder and move it over the old file.
- Scripts of the last session are in `C:\Users\vdhir\AppData\Local\Temp\claude\s\165911339373\scratchpad` and may be deleted at any time. Useful ones: `paint2.py` (the signs), `art.py` with `mock.py` (the UI pictures), `ui2.cs` (rebuilds the HUD prefab), `uit3.cs` and `uit4.cs` (UI tests), `watert.cs` (river to bowl), `grind.cs` (the mill).
- Older test scripts are in `C:\Users\vdhir\AppData\Local\Temp\claude\s\361607560716\scratchpad` and may be deleted at any time. Useful ones: `step1.cs`, `step2.cs`, `step3.cs` (the loop), `alone.cs` (each crop), `soups.cs` (all recipes), `toss.cs` (throwing), `cust.cs` (customers).
- The skills `unity-pipeline` (Editor control) and `game-character-motion` (character animation) are installed on this computer.
