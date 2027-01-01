<img src="Assets/Resources/Gramophone.png" width="96" align="right" alt="Golden gramophone">

# If Ten Million Fireflies

A musical game by **Muro** for Windows. Play a handpan in a moonlit forest. Each firefly carries a pitch, and every round becomes a song you can keep.

## Play your first loop

Download the **Windows x64 ZIP** attached to the GitHub release. Extract the entire folder and run **If Ten Million Fireflies.exe**. Keep the runtime files beside the executable. Unity is only needed to edit the game.

1. Alt-click one firefly to start a steady pulse.
2. Ctrl-click another to hold a ringing note.
3. Hold S and tap the third to improvise without catching it. Right-click a free firefly to hear a second pitch answer.
4. Press Space to release the pins. Open Studio and choose **Finish song & save WAV** to hear your take.

| Control | What happens |
| --- | --- |
| Click | Play a strike. Three regular releases on one firefly earn a catch. |
| Hold | Keep the firefly still and sustain its note. |
| S + click | Play without changing the catch counter. |
| Right-click | Split into a pair, up to seven fireflies. |
| Ctrl + click | Toggle a sustained note. |
| Alt + click | Toggle a repeating beat. |
| Space | Release all pins. |
| Esc | Open or close Studio. |

Recording begins with the first note. It captures the game's notes without using your microphone. The round ends at the catch goal, after five minutes of recording, or when you finish it in Studio. Studio leaves the recording clock running. Use **Open folder** on the results screen to find the WAV.

## Open the project

Use Unity **6000.7.1f1** with Windows build support. In Unity Hub, add the folder containing `Assets`, `Packages` and `ProjectSettings`. Open [Fireflies.unity](Assets/Fireflies.unity) and press Play.

For a Windows build, open **File → Build Profiles → Windows**, select Intel 64-bit, leave Development Build off and build into a new folder under `Builds/`.

## Learn from the code

- [Firefly](Assets/Firefly.cs) creates the group, handles mouse input and moves each insect.
- [Pins](Assets/Firefly.Pins.cs) keeps repeating notes on a shared clock.
- [Handpan](Assets/Handpan.cs) combines a strike with a sustained ringing layer.
- [Recorder](Assets/FireflyTake.cs) mixes the performance into a WAV.
- [Studio](Assets/Firefly.Menu.cs) draws the score, controls and replay screen.

The [learning guide](Firefly-Guide.md) includes experiments with intervals, timing and sustain.

## Beta notes

The game pauses in the background. It follows displays up to 60 Hz and targets 60 FPS on faster displays. WAVs export in the background. Before your first note, open Studio and select **Play last recording** to hear your latest saved take. The Windows build is unsigned. See the [changelog](CHANGELOG.md) and [asset notes](CREDITS.md).

## Cycling forest and jazz street

The saved scene starts with the original painted forest. Press **Esc** and use the **Scene** row to switch between **Original Forest**, **Cycling Forest** and **Jazz Street**. Switch mid-song without losing your score, pins or recording. The live band and its answering notes follow the volume slider and mute during playback. WAVs contain the handpan performance only. See the [scene guide](Tools/CyclingForest/README.md) for the art tools and note controls.
