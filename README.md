# Logic Lab

A 2D top-down sandbox game about **logic gates**: the tiny building blocks inside every computer.
Place switches, buttons, clocks and every basic gate (BUF, NOT, AND, OR, NAND, NOR, XOR, XNOR) on a grid,
wire them into lamps, buzzers and hex displays, and watch glowing signal pulses flow along the wires.

- **Sandbox:** build anything. Save up to **5 named circuits**, with undo/redo and adjustable simulation speed.
- **Challenges:** 12 puzzles, from "make a NOT gate out of NANDs" up to a full adder and a decoder.
- **Trophies:** 15 goals to unlock, like building a feedback loop or playing a tune on buzzers.
- **Ships as a Windows .exe:** see [Part 2](#part-2-make-the-exe).

The whole game (camera, grid, art, sound and UI) is **built by code when you press Play**,
so you don't have to set anything up in the Unity Editor.

---

## Part 1: Get it running (first time, about 30 minutes, mostly downloading)

### 1. Install Unity
1. Download **Unity Hub** from <https://unity.com/download> and install it.
2. Open Unity Hub and sign in (a free Unity account is fine). Pick the free **Personal** license when it asks.
3. In Unity Hub, go to **Installs → Install Editor** and install the newest **Unity 6 (LTS)** version.
   You don't need any extra modules for now; just click through with the defaults.

### 2. Download this project
The easiest way is **GitHub Desktop** (<https://desktop.github.com>):
1. Install it and sign in with your GitHub account.
2. **File → Clone repository**, pick this repository, choose a folder, and click **Clone**.

(Or, on this repo's GitHub page, click the green **Code** button → **Download ZIP**, and unzip it.)

### 3. Open it in Unity
1. In Unity Hub, go to **Projects → Add → Add project from disk**.
2. Select the cloned folder (the one containing `Assets`, `Packages` and `ProjectSettings`).
3. Click the project to open it. If Hub says the Editor version is missing, pick the Unity 6 version
   you installed and confirm. The first open takes a few minutes while Unity imports everything.

### 4. Play!
Press the **▶ Play** button at the top-center of the Unity window. That's it. The game starts in the
**Game** tab. Press Play again to stop.

> Tip: click the **Game** tab's resolution dropdown (it says *Free Aspect*) and choose **16:9** or
> **Full HD** so the layout looks right. Use **Play Maximized** (in the Game tab's toolbar) for a big view.

---

## How to play

| Action | Control |
|---|---|
| Choose a part | Click it on the bottom bar, or press **1**-**0** (and **Shift+1**-**4** for BUF, BUTTON, BUZZER, DISPLAY) |
| Place it | Left-click on the board |
| Wire two parts | Drag from a dot on the **right** side of a part (output) to a dot on the **left** side of another (input) |
| Flip a switch / press a button | Click it / hold the mouse down on it |
| Label a part | Double-click it, or hover it and press **L** |
| Undo / redo | **Ctrl+Z** / **Ctrl+Y** |
| Move a part | Drag it |
| Delete | Right-click a part or wire (or choose **Delete** / press **X**, then click) |
| Move the camera | Drag empty space, or **WASD** / arrow keys |
| Zoom | Mouse wheel |
| Frame everything | **F** |
| Pause / step one tick | **Space** / **.** |
| Slower / faster simulation | **[** / **]** (or the Speed button) |
| Save slots | **Saves** button or **F9** |
| Quick-save to the current slot | **F5** or **Ctrl+S** |
| Menu (settings, trophies, quit) | **Esc** |
| Fullscreen on/off | **F11** |
| Help | **H** |
| Run a challenge's test | **T** |

**Signals:** green = ON (1), grey = OFF (0). Hover over any part to see its rule.

**Saving:** click **Saves** to see your 5 slots. **Save here** asks for a name. Each slot shows its
name, size and when it was saved, with **Load**, **Rename** and **Delete** (click Delete twice to confirm).
Loading a slot can be undone with Ctrl+Z. Whatever is on the board is also kept automatically when you quit.

**Fun parts:**
- **BUTTON** is ON only while you hold it down.
- **BUZZER** beeps when its input turns ON. Its note depends on how high up the board it sits, on a
  scale where any mix of notes sounds good. Feed several from clocks and gates to make music.
- **DISPLAY** reads its four inputs as a binary number (8, 4, 2, 1) and shows it as a hex digit, 0-F.
- **BUF** copies its input one tick later: a tiny delay line.

**Challenges** (top-right button): each puzzle gives you fixed input switches and output lamps.
Build the circuit in the middle using only the allowed gates, then press **Run Test**. The game
tries every input combination and shows which rows are right. Try to solve each one with as few
gates as possible; your best score is saved.

**Timing:** the simulation runs at 20 ticks per second, and every gate takes one tick to update.
That delay is what lets feedback loops work: wire a NOT gate's output back into its own input and
you've built a blinking oscillator. Two NOR gates wired in a loop make a memory latch!

---

## How the code is organised

Everything lives in `Assets/LogicLab/Scripts/`:

| File | What it does |
|---|---|
| `Bootstrap.cs` | Starts the game automatically when you press Play |
| `GameManager.cs` | Creates the camera, grid and everything else; runs Sandbox and Challenge modes and the test checker |
| `Circuit.cs` | The simulation: holds all parts and wires and advances them tick by tick |
| `Part.cs` | One placed component (gate, switch, button, clock, lamp, buzzer, display) and how it looks |
| `PartInfo.cs` | The rules for each part type: how many pins, colour, name, and the logic itself |
| `Wire.cs` | A wire between two pins and how it's drawn |
| `Board.cs` | Mouse and keyboard controls |
| `Hud.cs` | The on-screen interface (toolbar, save slots, menu, trophies, settings, help) |
| `Challenges.cs` | The puzzle list. **Easy to add your own!** |
| `Achievements.cs` | The trophy list and the checks that unlock them |
| `SaveSystem.cs` | The 5 named save slots and the autosave, as JSON files |
| `Art.cs` / `Sfx.cs` | Generated sprites, colours and sound effects (no art files needed) |
| `../Editor/LogicLabBuild.cs` | Project setup and the **Logic Lab > Build Windows .exe** menu |

### Ideas for what to add next
- **Your own challenge:** copy one of the entries in `Challenges.cs` and change the inputs, outputs and the `Solve` rule.
- **A new gate** (for example a 3-input AND): add it to `PartType` and `PartInfo` and give it logic.
- **A new trophy:** add an entry to `Achievements.All` and call `Achievements.Unlock("your_id")` where it should happen.
- **Custom chips:** save a circuit and reuse it as a single block (that's how real CPUs are designed).
- **Memory challenges** (latches, flip-flops, counters) that test over time instead of with a truth table.

---

## Troubleshooting

- **Nothing responds to the mouse or keyboard / errors mention `UnityEngine.Input`:**
  go to **Edit → Project Settings → Player → Other Settings → Active Input Handling**, set it to
  **Both**, and let Unity restart.
- **Pink or missing graphics:** the game uses Unity's default (Built-in) renderer and built-in sprite
  shader. Don't switch the project to URP unless you know how to convert it.
- **Text in the Console like "Package ... has been updated":** that's normal on first open.
- **Where are my saves?** In `%USERPROFILE%\AppData\LocalLow\LogicLab\Logic Lab\` (files `slot1.json`
  to `slot5.json`). In Unity: **Logic Lab > Open Save Folder**.
- **Batch builds say "No valid Unity Editor license found":** open Unity Hub, sign in and activate the
  free Personal license (**Preferences → Licenses**), then try again.

---

## Part 2: Make the .exe

1. Open the project in Unity.
2. In the menu bar, click **Logic Lab > Build Windows .exe** and wait a minute or two.
3. Click **Show in Explorer**. The game is `Builds/Windows/LogicLab.exe`.

To share it, **zip the whole `Builds/Windows` folder**. The .exe needs the `LogicLab_Data` folder and
DLLs that sit next to it. The game opens fullscreen; press **F11** for a window, and **Esc → Quit to desktop** to exit.

The menu item also sets the product name, app icon and window settings, and creates
`Assets/Scenes/Main.unity` (the game builds itself from code, so that scene stays empty).

You can also build from a terminal in the project folder:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe" -batchmode -quit -projectPath . -executeMethod LogicLab.EditorTools.LogicLabBuild.BuildWindows -logFile build.log
```
