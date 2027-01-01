# If Ten Million Fireflies — Learning guide

Press Play and open Game. Try one experiment at a time. Only the original Firefly is saved in the scene. Use its Inspector outside Play mode to change Starting Count permanently.

## 1. Turn one into three

Open Assets/Firefly.cs. Start sets leader = this. Think of this as the insect running that line. flies.Add(this) puts the original in a list. That list now has one entry.

    while (flies.Count < count) AddFly();

For a target of three, the first pass takes the list from one to two. The next takes it from two to three. The condition is now false, so the loop stops.

    Firefly copy = Instantiate(this);
    copy.leader = this;

Instantiate copies the entire GameObject, including Glow, Sparks and the collider. The second line tells the copy who is in charge. When Unity later calls Start on the copy, its leader is already set, so it returns immediately. This prevents endless cloning.

Try Studio > + and watch the Hierarchy. Use minus to remove the most recently added copy. One to seven are supported. The limit keeps the targets apart and matches the seven available pitches. Each insect picks an independent path. Set Speed to zero for stationary practice.

## 2. Play the handpan

Tap any firefly. The complete strike plays even if you release immediately. Hold to freeze that firefly and extend its ringing tone. On release the insect moves again and the ringing layer fades over 0.85 seconds. The third release earns one point. Right-click for a split. A second firefly answers after 0.23 seconds, usually with a fifth, fourth or third when available. Seven is the limit.

Studio switches between D minor and D major. Try three fireflies with Speed at zero. Toggle the tuning and listen for the change in the middle note. Shuffle assigns distinct pitches from the current scale. The gramophone shows the last note or pair.

## 3. Read the hold code

In Firefly.cs, OnMouseDown sets isHeld and starts the sound. Update skips movement only for that insect. OnMouseUp calls ReleaseNote, which allows the original strike to finish.

In Handpan.cs, Strike selects the closest of three sampled registers. Pitch is a frequency ratio. Twelve semitones doubles it. Each register alternates two treatments of a strike. Ring.Tick brings in a seamless loop of just the ringing part after 0.16 seconds. Ring.Release records how long you held it. The same Level function controls live sound and WAV rendering.

Experiment with one value at a time. Change Tail from 0.85f to 1.3f for a softer ending. Change Delay from 0.16f to 0.3f to give the strike more time alone.

The samples are original Sound-generated handpan sounds processed for this project. They are not field recordings. The WAVs in Assets/Resources/Pan include two strike variants and a crossfaded loop per register.

## 4. Follow a flight

Drift chooses a destination anywhere in the clearing. It tries five points and prefers open space. The Inspector curves add bends, and close neighbours steer apart. Try changing the 3.2 and 7.6 second limits on nextTurn for more frequent turns. Hold one insect and watch the others move around it.

## 5. Finish a song

Choose Goal in Studio. The first note starts recording. Reach the target or the five-minute limit to save a WAV. Studio stops movement but the recording clock continues. Listen to your song replays the result. Open folder shows your files. The project records its own sounds and no microphone audio.

If the Editor preview looks pixelated, open Game > Free Aspect and turn off Low Resolution Aspect Ratios. Check for 1x scale.


## 6. Play with both hands free

1. Set Studio speed to zero for the first exercise. Use 90 BPM for an easy pulse.
2. Ctrl-click one insect. The gold HOLD tag means it will stay still and ring when you release the mouse. You can also press Ctrl during an ordinary hold to pin without a second strike.
3. Alt-click another insect. The mint BEAT tag flashes once per beat. The first beat pin sets the downbeat. Later ones join the same clock.
4. Play the remaining insects normally. Only manual catches earn points. Right-click a free insect to add another.
5. Repeat a shortcut to turn off that pin. Use the other shortcut on a pinned insect to switch modes. Space or Studio > Stop all pins releases the group. Let the tails fade.

Studio changes the shared tempo from 40 to 180 BPM in steps of five. The pins continue when Studio is open. A new scale or shuffle can retune pins. Removing a firefly clears its pin. The end of the round releases all pins before saving your song.

## Read Firefly.Pins.cs

Pin is an enum with three possibilities. Off means manual play. Hold owns a separate ringing voice. Beat uses a single shared clock on the leader. OnMouseDown checks the modifier before setting isHeld, so releasing the mouse does not accidentally score a point.

Try 60 BPM and listen for one strike per second. Then set 120 BPM. The expression 60.0 / bpm halves the length of a beat when you double the tempo. TickBeats schedules each strike just before it is due to reduce frame timing jitter.


## 7. Play without catching

Hold S before you click. BeginPress remembers the choice. OnMouseUp releases the sound and returns before it can change fireflyClick, size or score. A safe note still counts as music. Use Studio > Finish song & save WAV to end a round with zero catches.

## 8. Share a Windows build

Send the entire ZIP in Builds, including the executable, UnityPlayer.dll, MonoBleedingEdge, the Data folder and the other runtime files. Your friend can extract everything together and double-click If Ten Million Fireflies.exe. They do not need the Unity Editor.

To rebuild after making changes, save the Fireflies scene. Open File > Build Profiles, choose Windows, choose Intel 64-bit or x86_64, and check that Assets/Fireflies.unity is enabled in the scene list. Turn off Development Build. Build into a new empty folder outside Assets. Use a windowed 1280 by 720 player and enable resizing to match the supplied version.

Zip the entire output folder, excluding debug symbols and folders labelled DoNotShip. Extract your ZIP to a fresh location and play it once before sharing. The included Windows build is unsigned. Your own Editor recordings, project source and backups do not belong in the ZIP.

