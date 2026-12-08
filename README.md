# WPG 3 Hippoooo

A local couch-multiplayer party game made in Unity. One to four hippo office workers share a single screen, each on their own gamepad, and compete in minigames. After every round the scores go to a podium, and the last-place hippo gets fired. Rounds repeat until only one hippo is left.

There is no online play. Everyone plays on the same machine.

## Requirements

- **Unity 6000.3.5f1** (Unity 6). Open the project with this exact editor version from Unity Hub to avoid an upgrade prompt.
- Universal Render Pipeline (URP 17.3)
- Input System 1.17 (the new Input System, not the legacy Input Manager)
- Cinemachine 2.10
- One gamepad per player (Xbox, PlayStation or any controller Unity's Input System recognizes). A keyboard works as one extra player for testing.

All packages are listed in `Packages/manifest.json` and are restored automatically when the project opens.

## Getting started

1. Clone the repository and add the folder to Unity Hub.
2. Open it with Unity 6000.3.5f1.
3. Open `Assets/Scenes/Menu Proto.unity`.
4. Plug in the gamepads, then press Play.

Always start from **Menu Proto**. The later scenes read the joined players and scores from static bridges (see below), so starting them directly only gives you their testing fallback behaviour.

## Controls

Button names use the Xbox layout. On a PlayStation controller, A is Cross, B is Circle, X is Square and Y is Triangle.

### Menu and lobby (Menu Proto)

| Action | Gamepad | Keyboard |
| --- | --- | --- |
| Navigate menus | Left stick / D-pad | WASD / arrow keys |
| Confirm / Play | A | Enter |
| Open settings (main menu) | Y | |
| Back / Quit | B | |
| **Join the room** | **X** | E |
| Start the game (once at least 1 player joined) | A | |

Players join in order and get a fixed color for the whole session: 1st Red, 2nd Blue, 3rd Green, 4th Yellow. A device can only join once, and the room holds at most four players.

### MiniGame2 (conveyor delivery)

| Action | Gamepad | Keyboard |
| --- | --- | --- |
| Move | Left stick | WASD / arrow keys |
| Dash | A | Space |
| Pick up / drop a box, or drop it in / steal it from a Drop Zone | X | E |

### Podium Rank

Press **A** on any controller (or Enter on the keyboard) to continue once all hippos are shown.

## Game flow

The scenes enabled in **File > Build Settings** run in this loop:

```
Menu Proto ──▶ MiniGame2 ──▶ Podium Rank ──▶ Fired Cutscene ──┐
                   ▲                                          │
                   └──────── 2 or more players left ◀─────────┘
```

1. **Menu Proto**: main menu, mode selection and the room. Players join here (`RoomManager`), which records each player's input device in `RoomBridge`. Starting loads `MiniGame2`.
2. **MiniGame2**: boxes ride a conveyor belt and players carry them to their own colored Drop Zone, or steal from someone else's. `PlayerManager` spawns one hippo per active slot using the devices stored in `RoomBridge`. After a 3-2-1-GO countdown, `GameTimer` runs for 180 seconds, then writes each zone's box count to `ScoreBridge` and loads `Podium Rank`.
3. **Podium Rank**: shows the hippos on the podium in score order (`Podium`). Pressing A loads `Fired Cutscene`.
4. **Fired Cutscene**: the last-place hippo is fired (`FiredSceneController`). The player is marked as eliminated with `RoomBridge.Eliminate`. If 2 or more players are still active, `MiniGame2` loads again without them. When only one is left, the loop ends and the game stays on this scene. A single-player session skips the cutscene and returns to `Menu Proto`.

## How data moves between scenes

Unity unloads everything when a scene changes, so two static classes carry the session data across scenes.

### RoomBridge (`Assets/Script/Main Menu/RoomBridge.cs`)

Holds the players who joined in the room.

- `JoinedPlayers`: list of `JoinedPlayerData` (control scheme, input devices, `eliminated` flag). The index is the player's slot and never changes during a session: 0 Red, 1 Blue, 2 Green, 3 Yellow. The slot also matches the Drop Zone index in the minigame.
- `Eliminate(slot)`, `IsSlotActive(slot)`, `ActiveCount`: used by the fired loop. Eliminated players stay in the list and are only flagged.
- `GetPlayerIndex(device)`, `IsDeviceJoined(device)`: look up a slot by input device.
- `ResetRoom()`: clears the room when a session ends.

### ScoreBridge (`Assets/Script/Podium/ScoreBridge.cs`)

Holds the result of the last minigame.

- `SetResults(list)`: takes a list of `PlayerResult` (`playerIndex`, `playerName`, `score`), sorts it from highest to lowest score and assigns `rank`. Tied scores share a rank, and on a tie the lower slot comes first.
- `Results`, `HasResults`: read by `Podium` and `FiredSceneController`. The last entry in `Results` is the player who gets fired.
- `Clear()`: called when the loop ends.

A new minigame only needs to fill `ScoreBridge.SetResults` with one entry per active slot and load `Podium Rank` to join the loop.

## Project layout

```
Assets/
  Scenes/          Game scenes (see Build Settings for which are in use)
  Script/          Gameplay code
    Main Menu/     Menu, room/lobby, RoomBridge
    Podium/        Podium, ScoreBridge
    FIred Scene/   Fired cutscene
    MiniGame1/     Rhythm (QTE) minigame, not in the loop yet
    *.cs           MiniGame2: player, boxes, conveyor, camera, timer
  Prefab/          Player and gameplay prefabs
  InputSystem_Actions.inputactions   Menu/lobby input (includes the Join action)
  Multiplayer4.inputactions          In-game input (Move, Dash, Interact, Rhythm map)
```

Code comments and log messages are written in Indonesian.

## Work in progress

- **MiniGame1** (rhythm QTE "Ayodance") exists but is disabled in Build Settings and does not report scores to `ScoreBridge` yet.
- `Prototypr.unity` and `Main Menu.unity` are older scenes kept in the project but disabled in Build Settings.
- When the last player remains, the Fired Cutscene has no next scene set, so the game does not return to the menu on its own.

## Team and workflow

Work happens on feature branches that are merged into `main` through pull requests.
