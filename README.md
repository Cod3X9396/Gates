# Logic Lab

A 2D top-down sandbox game about **logic gates**: the tiny building blocks inside every computer.
Place switches, buttons, clocks and every basic gate (BUF, NOT, AND, OR, NAND, NOR, XOR, XNOR) on a grid,
wire them into lamps, buzzers and hex displays, and watch glowing signal pulses flow along the wires.
**TOGGLE** and **MEMORY** parts remember a bit, so you can build counters and memory too.

- **Guide: build a computer.** 13 chapters take you from one gate to a **working, programmable 4-bit computer**,
  explaining each idea and unlocking ready-made chips (adders, registers, a program counter) as you solve the steps.
- **Translators:** **NUMBER** turns a number you type into binary, and **DECIMAL** turns binary back into a number.
  Choose how many bits (pins) each one has, from 1 to 16.
- **Make your own games:** light up an 8x8 **SCREEN**, steer with the **KEYPAD**, roll **RANDOM** numbers and keep score
  with a **COUNTER**. Load **Examples > Catch the dot** to play one and take it apart.
- **Copy and paste:** drag a box around parts to move, copy or delete them together.
- **Sandbox:** build anything. Save up to **5 named circuits**, with undo/redo and adjustable simulation speed.
- **Chips:** like `def` in Python. Turn any circuit into one reusable part and stack it as many times as you like.
- **Examples:** ready-made circuits (binary counter, memory latch, music box, full adder...) to load and take apart.
- **Challenges:** 22 puzzles, from "make a NOT gate out of NANDs" to a full adder, timed puzzles where the
  circuit has to remember (latches, counters, flip-flops, registers) and the computer's control unit.
  Each has a **par**: match it for a PERFECT. Plus 5 **programming puzzles** for the computer you build.
- **Endless puzzles:** a new made-up truth table every time, in Easy, Medium and Hard, with a streak to keep going.
- **Trophies:** 24 goals to unlock, like building a feedback loop, playing a tune on buzzers or running your first program.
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
| Choose a part | Click it on the bottom bar, or press **1**-**0** (**Shift+1**-**0** for BUF, BUTTON, BUZZER, DISPLAY, TOGGLE, MEMORY, ROM, NUMBER, DECIMAL, SCREEN; **K** KEYPAD, **R** RANDOM, **N** COUNTER) |
| Place it | Left-click on the board |
| Wire two parts | Drag from a dot on the **right** side of a part (output) to a dot on the **left** side of another (input) |
| Flip a switch / press a button | Click it / hold the mouse down on it |
| Label a part | Double-click it, or hover it and press **L** |
| Change a CLOCK's speed | Double-click it (1/4 Hz to 5 Hz) |
| Write a program into a ROM | Double-click the ROM |
| Change a NUMBER | Click it (+1), Shift+click (-1), or double-click to type a number |
| Change how many bits a NUMBER / DECIMAL / RANDOM / COUNTER has | Double-click it, then **-** / **+** |
| The step-by-step computer guide | **Guide** button (top bar) |
| Your chips (make, place, edit) | **CHIPS** button or **C** |
| Undo / redo | **Ctrl+Z** / **Ctrl+Y** |
| Move a part | Drag it |
| Select several parts | **Shift+drag** a box around them (**Ctrl+click** adds or removes one, **Ctrl+A** selects all) |
| Move / delete the selection | Drag any selected part / **Delete** |
| Copy / cut / paste / duplicate | **Ctrl+C** / **Ctrl+X** / **Ctrl+V** / **Ctrl+D** (with nothing selected, uses the part under the mouse) |
| Use a KEYPAD | Arrow keys and **Enter** (FIRE), or click its buttons |
| Delete | Right-click a part or wire (or choose **Delete** / press **X**, then click) |
| Move the camera | Drag empty space, or **WASD** / arrow keys (just WASD while there's a KEYPAD on the board) |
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
- **TOGGLE** remembers one bit and flips it each time a pulse *ends* (its Pulse input goes ON, then OFF).
  Its **Clear** input sets it back to 0.
- **MEMORY** remembers one bit: while **Write** is ON it copies **Data**; when Write turns OFF it keeps that value.
- **NUMBER** and **DECIMAL** are translators. NUMBER sends a number out as binary, one bit per pin, and DECIMAL
  reads binary on its pins and shows the number. The top pin is worth the most (with 8 bits: 128, 64, 32, 16, 8, 4, 2, 1),
  and each pin is labelled with its value. Double-click either one to pick how many bits it has (1 to 16, 8 to start):
  more bits means more pins and bigger numbers. Pins are added or removed at the top, so your wires stay on the same bits.
  Type a number too big for the bits and the NUMBER grows to fit. Load **Examples > Number translator** to try it.
- **SCREEN** has 8x8 pixels and two dots. X and Y (3 bits each, 0 to 7, with 0,0 at the bottom left) say where each dot is.
  **DRAW** leaves a trail behind the yellow dot and **CLR** wipes it. The pink dot only shows once it's wired up.
  **HIT** turns ON when the dots touch, or when the yellow dot moves onto a pixel that's already drawn.
- **KEYPAD** turns the arrow keys and Enter into five outputs.
- **RANDOM** picks a new random number each time **ROLL** turns ON.
- **COUNTER** adds 1 when **+1** turns ON and takes away 1 when **-1** turns ON, wrapping around at both ends. **RST** sets it to 0.
  Wire a KEYPAD's left and right into one and you have a dot you can steer.
- **ROM** holds a 16-line program. Its 4 inputs pick a line (the address) and its 6 outputs show that line's
  instruction: 2 opcode bits and a 4-bit number. Double-click it to write the program.

**Building a computer (the Guide):** press **Guide**. Each chapter explains one idea (binary, adders,
multiplexers, latches, flip-flops, registers, the program counter, the control unit) and links to the
challenge where you build it. Solving those unlocks **built-in chips** (HALF ADD, FULL ADD, ADD 4, MUX,
MUX 4, D FLIP, REG 4, PC 4) so you never rebuild the same thing twice. Use **CHIPS > Inside** on any of them,
even locked ones, to see exactly how it's made, all the way down to gates.

Chapter 12 loads the finished **4-bit computer** (also in **Examples**). Every clock tick it fetches one
instruction from the ROM, decodes it and executes it. It understands four instructions:

| Instruction | Opcode | What it does |
|---|---|---|
| `LDI n` | 00 | A = n |
| `ADD n` | 01 | A = A + n (wraps around past 15) |
| `OUT` | 10 | show A on the OUT display |
| `JMP n` | 11 | go to line n |

Double-click the ROM to write a program (the green line is the one running), then press **Check** on the
programming puzzles in chapter 12: show 7, count by threes, count down, powers of two and a bounce.
Closing the editor after a change restarts the computer from line 0.

**Chips (your own parts, like functions):**
1. Build a circuit. Its **SWITCHES** (and BUTTONS) will be the chip's inputs and its **LAMPS** the outputs,
   in top-to-bottom order. Label them (double-click) to name the pins, e.g. A, B, Sum, Carry.
2. Press **CHIPS** (or **C**) > **Make chip from this board** and give it a name, like *Half Adder*.
3. Now **Place** it as often as you like. Each copy works exactly like the circuit inside it.

Chips can contain other chips: make a *Full Adder* from two *Half Adder* chips, then a 4-bit adder from
four Full Adders. **Edit** opens a chip's circuit on the board; change it and make it again with the same
name to update it. In challenges you can only use the chips that challenge allows. Your chips live in `chips.json` next to your saves.
Up to 16 chips, each with up to 8 inputs and 8 outputs.

**Building a binary counter** (load **Examples > Binary counter** to see one):
1. Put down a CLOCK (or a BUTTON, to count your own presses) and four TOGGLEs in a row.
2. Wire the clock into the first TOGGLE's top input (Pulse), then each TOGGLE's output into the next one's Pulse.
3. Wire the TOGGLEs into a DISPLAY: the first is the 1s bit, then 2s, 4s, 8s (the display's pins are 8, 4, 2, 1 from the top).

Why it works: the first TOGGLE flips on every pulse. Whenever a bit goes from 1 back to 0, that's a
*carry*, and it ends a pulse for the next TOGGLE, which flips. That's exactly how counting in binary
works: 0000, 0001, 0010, 0011... Wire one BUTTON into every Clear input to reset it to 0.

**Challenges** (top-right button): each puzzle gives you fixed input switches and output lamps.
Build the circuit in the middle using only the allowed parts, then press **Run Test**. The game
tries every input combination and shows which rows are right. **Timed** puzzles flip the
switches in a set order instead, so your circuit has to remember what came before. Every puzzle has a
**par**, the fewest parts we know of: match it for a **PERFECT** (or beat it!). Your best score is saved.

**Endless puzzles** (at the top of the Challenges list) are made up on the spot by wiring random gates together, so there's
always an answer. Solve one and press **Next** to grow your streak. **Skip** gives up on a puzzle and ends the streak.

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
| `Part.cs` | One placed component (gate, switch, button, clock, lamp, buzzer, display, toggle, memory) and how it looks |
| `PartInfo.cs` | The rules for each part type: how many pins, colour, name, and the logic itself |
| `Wire.cs` | A wire between two pins and how it's drawn |
| `Board.cs` | Mouse and keyboard controls |
| `Selection.cs` | Box-select, group move, copy and paste |
| `Gadgets.cs` | How the SCREEN, RANDOM and COUNTER parts work |
| `Hud.cs` | The on-screen interface (toolbar, save slots, menu, trophies, settings, help) |
| `Challenges.cs` | The puzzle list, including timed ones. **Easy to add your own!** |
| `Endless.cs` | Makes up the endless puzzles and keeps the streaks |
| `Examples.cs` | The ready-made example circuits |
| `Chips.cs` | Your chip library (chips.json) and the logic that runs inside each placed chip |
| `Builtins.cs` | The built-in chips you unlock in the Guide, each built from gates and smaller chips |
| `Computer.cs` | The computer's instruction set, the ROM encoding and the programming puzzles |
| `Guide.cs` | The chapters of the "Build a Computer" guide |
| `Achievements.cs` | The trophy list and the checks that unlock them |
| `SaveSystem.cs` | The 5 named save slots and the autosave, as JSON files |
| `Art.cs` / `Sfx.cs` | Generated sprites, colours and sound effects (no art files needed) |
| `../Editor/LogicLabBuild.cs` | Project setup and the **Logic Lab > Build Windows .exe** menu |

### Ideas for what to add next
- **Your own challenge:** copy one of the entries in `Challenges.cs` and change the inputs, outputs and the `Solve` rule.
- **A new gate** (for example a 3-input AND): add it to `PartType` and `PartInfo` and give it logic.
- **A new trophy:** add an entry to `Achievements.All` and call `Achievements.Unlock("your_id")` where it should happen.
- **Your own example:** add an entry to `Examples.All` with a function that places parts and wires.

---

## Troubleshooting

- **Nothing responds to the mouse or keyboard / errors mention `UnityEngine.Input`:**
  go to **Edit → Project Settings → Player → Other Settings → Active Input Handling**, set it to
  **Both**, and let Unity restart.
- **Pink or missing graphics:** the game uses Unity's default (Built-in) renderer and built-in sprite
  shader. Don't switch the project to URP unless you know how to convert it.
- **Text in the Console like "Package ... has been updated":** that's normal on first open.
- **Where are my saves?** In `%USERPROFILE%\AppData\LocalLow\LogicLab\Logic Lab\` (files `slot1.json`
  to `slot5.json`, and your chips in `chips.json`). In Unity: **Logic Lab > Open Save Folder**.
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
