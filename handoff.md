# Project-Soup handoff

Written 2026-12-31, for a new chat that has not seen the earlier work.

## Where things stand

- First-person soup shop game in a village. Unity 6000.7.0f1, URP. Main scene: `Assets/Scenes/Village.unity`.
- Branch `URP/Level_Design` (main branch is `main`). All work is committed and pushed in `1ac7ba7` "Add soup-making gameplay, villagers and ragdolls". Only this file is new.
- The full loop is playable: harvest, cut, cook, fill, cap, serve, get paid.
- Nothing is in progress. The user has not chosen the next feature.

## How the user wants to work

- The user describes the gameplay; build exactly that, at that size. No extra options, generality or future-proofing.
- A description or an idea is not a work order. Say whether it works and what will happen, then wait for a go.
- Mention problems you notice in a line or two. Do not fix them uninvited.
- If a request is ambiguous, ask one short question.
- If something breaks saves, orphans data or needs manual steps, say so before doing it.
- Commit or push only when asked. The user writes English and Hinglish.

## The game now

1. **Harvest:** pick up the bucket, put it down near plants, pick vegetables by hand and put them in. It holds 12.
2. **Cut:** carry the bucket to the shop, put vegetables on the table or board, pick up the knife. One click per cut; 3 cuts make 4 pieces.
3. **Cook:** put the pieces in a pot. All pieces of a vegetable go in together. When a recipe is complete it cooks for 15 s and gives 4 bowls.
4. **Serve:** take a bowl, fill it, put a cap on it, give it to a customer. It is takeaway: they pay and carry it home.

The player holds one thing at a time.

| Input | Action |
|---|---|
| WASD, mouse, Shift, Space | Move, look, sprint, jump |
| Left mouse or E | Use what is in the middle of the view, or hit the villager there |
| Right mouse, G or right trigger | Throw what is in hand |

| Soup | Ingredients | Price (coins) |
|---|---|---|
| Tomato | 3 tomatoes | 10 |
| Potato | 3 potatoes | 12 |
| Corn chowder | 2 corn, 1 potato | 18 |
| Cabbage and tomato | 2 cabbages, 2 tomatoes | 22 |
| Rice congee | 3 rice, 1 cabbage | 24 |
| Village special | 1 of each of the five crops | 40 |

- The pot refuses an ingredient that cannot lead to one of these six soups.
- Customers accept any soup for now. This was the user's choice; specific orders come later.
- 14 villagers roam the paths and avoid each other. A villager who is hit, by hand or by a thrown item, becomes a ragdoll, gets up and runs home. A customer who is hit leaves without buying.
- The item you look at gets a solid white outline.

## Where the code is (`Assets/Scripts`)

| File | What it does |
|---|---|
| `Player/FirstPersonHands.cs` | Hands and every player action. The knife's place in the hand is set in the Inspector with `knifeInHandPosition` and `knifeInHandRotation` |
| `Player/Grip.cs` | How fingers close around each kind of item |
| `Player/IUsable.cs` | Interface for things the player can look at and use |
| `Plant.cs`, `TomatoPlant.cs`, `CropPlant.cs` | Pickable plants. `CropPlant` finds the potatoes, cobs, cabbage heads and rice tufts inside the crop mesh |
| `Vegetable.cs`, `MeshCutter.cs` | A picked vegetable, and cutting it |
| `Soup/` | `Bucket`, `Worktop`, `Knife`, `SoupPot`, `SoupRecipe`, `BowlStack`, `SoupBowl`, `CapStack`, `Thrown` |
| `Characters/Villager.cs` | Base for all villagers. `Roamer` strolls, `Customer` buys soup |
| `Characters/Legs.cs`, `Ragdoll.cs`, `CharacterRig.cs` | Walking with planted feet, physics when hit, the skeleton |
| `Characters/CustomerSpawner.cs` | Sends customers and roaming villagers |
| `Motion.cs`, `Wobble.cs` | Springy motion |
| `OutlineFeature.cs` | Ink lines and the white hover outline |

- **Recipes:** `Assets/Recipes/*.asset`. A new one must also be added to both pots in `Assets/Prefabs/Village/SoupShop.prefab`.
- **Crop prefabs:** `Assets/Prefabs/Valley/{Potato,Corn,Cabbage,Rice}1` to `3`.
- **Vegetables per plant:** 4 potatoes, 2 corn, 1 cabbage, 8 rice.
- **Layers:** villagers are on layer 2 (Ignore Raycast), the player on layer 6 (Player).

## Things to know before changing code

- `VillageGenerator` replaces everything it generated before. Do not run Generate without asking.
- `CropPlant` finds vegetables by the part of the crop texture they use. Changing that texture layout or the crop meshes breaks picking.
- Crop shapes are cached per mesh, because there are 1,914 plants. Keep that when editing `CropPlant`.
- Picked crops and cut faces have their own materials (`PickedCrops`, `PickedRice`, `PotatoCut`, `CornCut`, `CabbageCut`) so that they keep their colour in the shop's shade.
- Every vegetable's aim collider is 0.1 on purpose. A bigger one on rice blocked the potato behind it.

## Known issues, not fixed

- Customers wait if the player stands in their path.
- Coins are counted but not shown, and no text shows recipes or what is in the pot.
- A filled bowl cannot be put down on a table.
- Picked crops do not grow back.
- A cabbage could not be put on one spot next to the knife, probably for lack of room. Other spots work.
- In one early throw test two throws missed, and the cause was not found. The final test hit 12 of 12.

## What was tested

- Passed in Play Mode with a simulated gamepad: the full loop, picking and cutting all five crops, cooking all six soups, throwing, ragdolls and customers leaving. The Console had 0 errors.
- Not tested: a real mouse and keyboard, or a build.

## Plan agreed with the user

1. Playable loop: **done**.
2. Five crops and six soups: **done**. Still to do in this stage:
   - Crops regrow after 2 to 4 minutes.
   - Customers order a specific soup.
   - Recipes are bought with coins. Prices are not decided.
3. Bulk orders from hill villages, with hand-packed boxes and a delivery cart.
4. Conveyor factory on the player's land, snapped to a grid: storage crate, chopper, auto-cooker, packer (10 bowls per box) and belts.
5. Saving and balancing.

The earlier plan also had a cheap "mixed soup" for unknown mixes. It was left out because the pot now refuses those mixes.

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
- Earlier test scripts are in `C:\Users\vdhir\AppData\Local\Temp\claude\s\361607560716\scratchpad` and may be deleted at any time. Useful ones: `step1.cs`, `step2.cs`, `step3.cs` (the loop), `alone.cs` (each crop), `soups.cs` (all recipes), `toss.cs` (throwing), `cust.cs` (customers).
- The skills `unity-pipeline` (Editor control) and `game-character-motion` (character animation) are installed on this computer.
