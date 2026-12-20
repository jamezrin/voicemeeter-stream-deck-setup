# Stream Deck and helper installation

Build the project using [the README](../README.md). `Devices.local.psd1` is read at build time. Match the names shown for WDM devices in the Potato menus, including language and parentheses. The local plugin and helper use the default Potato installation path under `C:\Program Files (x86)\VB\Voicemeeter`.

## Install

1. Install the official Discord and Voicemod Marketplace plugins from the [requirements](../README.md#build). Sign in or authorize Discord in the Stream Deck app when prompted.
2. Exit Stream Deck from its tray menu. Copy the complete generated `dist\io.github.jamezrin.voicemeeterdesk.sdPlugin` folder into `%APPDATA%\Elgato\StreamDeck\Plugins`. Start Stream Deck again.
3. Import `dist\Desk Control.streamDeckProfile` by opening the file or using the Stream Deck profile import command. Select the new **Desk Control** profile for the 15-key Deck.
4. Copy the complete `dist\Voicemeeter Gaming Ducking` folder into `%LOCALAPPDATA%`. With Voicemeeter Potato and MacroButtons running, start `GamingDucking.exe` from that folder. Make a startup shortcut to this executable if desired. Keep a single installed copy of the helper and preserve your existing `Ducking.ini` and `BroadcastVolume.txt` when updating it.
5. On the Voicemod page, click the **Change Voice** key and the two **Play Sound** keys in the Stream Deck editor. Pick a voice and clips from your own library.

The included [profile](../profiles/Desk%20Control.streamDeckProfile) can be imported directly after the matching local plugin and the Marketplace plugins are installed. For a different Stream Deck model, edit the model code in your local devices file and adapt the key coordinates in the [profile builder](../src/deck/Build-DeskProfile.ps1).

## Update an existing installation

1. Export your current Stream Deck profile as a backup. Rebuild using your `Devices.local.psd1`.
2. With Stream Deck closed, replace the local plugin folder with the newly built folder. Restart Stream Deck and import the new profile to get the grouped layout and Discord artwork. Reassign your Voicemod voice and sound slots in the imported profile.
3. In the installed ducking helper folder, run `.\GamingDucking.exe --stop`. After the running instance exits, replace its executable and restart it. Keep your installed `Ducking.ini` and `BroadcastVolume.txt` to retain your thresholds and volume. If you use push-to-talk, also keep `GamePushToTalk.txt` and any `GameMicMode.txt`. The Game Mic integration requires the updated plugin and helper together.

## Home layout

| Row | Keys from left to right |
|---|---|
| Top | Mic · Game Mic · Discord Mic · Discord Audio · Headset |
| Middle | Game Music · Ducking · Game Level − · Game Level + · Speakers |
| Bottom | Outputs · Previous · Play/Pause · Next · AirPods |

- **Mic** toggles the physical microphone for both chats. **Game Mic** toggles only the game’s voice feed. When Mic is muted, Game Mic can be enabled for the next time you unmute the physical mic.
- **Discord Mic** toggles Discord’s own mute state. **Discord Audio** toggles Discord deafen. Purple shows **Live** or **Listening**. A coral icon with a slash shows **Muted** or **Deafened**.
- **Game Level −** and **Game Level +** show the current game-chat music level and adjust it by 2 dB between −60 and +12 dB. The level applies to the B2 music feed. Headphone music uses the A2 listening mix.
- **Ducking** shows **Game Music Off**, **Waiting for Music**, **Ready**, **Lowering Music**, **Game Mic Muted**, or **Bypassed**. Press it to toggle the automatic ducking setting. Unmuting Game Mic lets automatic ducking resume when it was enabled.

## Optional game push-to-talk

To enable global **V** push-to-talk, put a single `*` in `GamePushToTalk.txt` in the installed ducking helper folder, then restart the helper and Stream Deck. Put a game's Windows process name without `.exe` in the file to limit the key to that game during gameplay. Set the game to use its continuously open voice mode and **Voicemeeter Out B2** as its microphone. Voicemeeter opens the B2 mic send while V is held and lets the music feed continue between presses.

When the push-to-talk configuration is active, **Game Mic** cycles through **Hold V**, **Always Open**, and **Disabled**. The selected mode persists across restarts. The global **Mic** button still mutes the physical microphone in every mode. A plain V press can open B2 while typing in global push-to-talk mode. Shortcuts such as **Ctrl+V** still paste normally. Clear conflicting in-game V bindings as needed.

## Other pages

- **My Music −** and **My Music +** sit together in the top row of **Outputs**. Each press changes the music in the A2 listening mix by 2 dB and displays its current gain. The two **Game Level** keys on Home control the separate B2 music feed. Game playback uses its own strip.

- **Outputs** has device pins, a WDM output picker, Windows volume controls, and a link to Voicemod. The output keys switch the A2 listening device. Choosing the A1 clock device for listening, such as **Speakers**, runs the mixer on its internal clock until you switch to another output. Hold the top-left **Reset Audio** key for at least 0.75 seconds to restart the mixer engine. If a hardware key shows **Unavailable**, check the device connection and the Windows endpoint name in your local devices file. For AirPods, select the stereo playback device and use your physical microphone for chat.
- **Voicemod** has the chat routing toggle, voice changer, voice preset and random voice, local monitoring, soundboard keys, bleep, Stop All Sounds, and the global mic mute. The bottom-center **Clean Mic** key returns chat to the physical mic and stops soundboard playback. The Game Mic setting is preserved when you switch routes.

To check the plugin’s connection from a PowerShell prompt, run `.\DeskAudio.exe --check` from the generated plugin directory while Potato is running. It prints the mixer details the keys use for status. The profile includes the standalone official Stop All Sounds action and a Multi Action that combines it with the local clean-mic route.
