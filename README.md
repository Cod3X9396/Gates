# Logic Lab

A 2D top-down sandbox game about **logic gates**: the tiny building blocks inside every computer.
Place switches, gates (NOT, AND, OR, NAND, NOR, XOR, XNOR), clocks and lamps on a grid, wire them
together and watch the signals flow. Then work through 12 puzzle **Challenges**, from
"make a NOT gate out of NANDs" up to a full adder and a decoder.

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
| Choose a part | Click it on the bottom bar, or press **1**-**0** |
| Place it | Left-click on the board |
| Wire two parts | Drag from a dot on the **right** side of a part (output) to a dot on the **left** side of another (input) |
| Flip a switch | Click it |
| Move a part | Drag it |
| Delete | Right-click a part or wire (or choose **Delete** / press **X**, then click) |
| Move the camera | Drag empty space, or **WASD** / arrow keys |
| Zoom | Mouse wheel |
| Frame everything | **F** |
| Pause the simulation | **Space** |
| Save / load the sandbox | **F5** / **F9** (or the buttons, top right) |
| Help | **H** |
| Run a challenge's test | **T** |

**Signals:** green = ON (1), grey = OFF (0). Hover over any part to see its rule.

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
| `Part.cs` | One placed component (gate, switch, clock, lamp) and how it looks |
| `PartInfo.cs` | The rules for each part type: how many pins, colour, name, and the logic itself |
| `Wire.cs` | A wire between two pins and how it's drawn |
| `Board.cs` | Mouse and keyboard controls |
| `Hud.cs` | The on-screen interface (toolbar, buttons, panels) |
| `Challenges.cs` | The puzzle list. **Easy to add your own!** |
| `SaveSystem.cs` | Saving and loading circuits as JSON |
| `Art.cs` / `Sfx.cs` | Generated sprites, colours and sound effects (no art files needed) |

### Ideas for what to add next
- **Your own challenge:** copy one of the entries in `Challenges.cs` and change the inputs, outputs and the `Solve` rule.
- **A new gate** (for example a 3-input AND): add it to `PartType` and `PartInfo` and give it logic.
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
- **To build a standalone game:** **File → Build Profiles** (or Build Settings), click **Add Open Scenes**
  (save the scene first with **File → Save As**, e.g. `Assets/Scenes/Main.unity`), then **Build**.
