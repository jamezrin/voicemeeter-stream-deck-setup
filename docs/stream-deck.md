# Stream Deck and helper installation

Build the project using [the README](../README.md). `Devices.local.psd1` is read at build time. Match the names shown for WDM devices in the Potato menus, including language and parentheses. The local plugin and helper use the default Potato installation path under `C:\Program Files (x86)\VB\Voicemeeter`.

## Install

1. Install the official Discord and Voicemod Marketplace plugins from the [requirements](../README.md#build). Sign in or authorize Discord in the Stream Deck app when prompted.
2. Exit Stream Deck from its tray menu. Copy the complete generated `dist\io.github.jamezrin.voicemeeterdesk.sdPlugin` folder into `%APPDATA%\Elgato\StreamDeck\Plugins`. Start Stream Deck again.
3. Import `dist\Desk Control.streamDeckProfile` by opening the file or using the Stream Deck profile import command. Select the new **Desk Control** profile for the 15-key Deck.
4. Copy the complete `dist\Voicemeeter Gaming Ducking` folder into `%LOCALAPPDATA%`. With Voicemeeter Potato and MacroButtons running, start `GamingDucking.exe` from that folder. Make a startup shortcut to this executable if desired. Keep a single installed copy of the helper and preserve your existing `Ducking.ini` and `BroadcastVolume.txt` when updating it.
5. On the Voicemod page, click the **Change Voice** key and the two **Play Sound** keys in the Stream Deck editor. Pick a voice and clips from your own library.

The included [profile](../profiles/Desk%20Control.streamDeckProfile) can be imported directly after the matching local plugin and the Marketplace plugins are installed. For a different Stream Deck model, edit the model code in your local devices file and adapt the key coordinates in the [profile builder](../src/deck/Build-DeskProfile.ps1).

## Controls

| Page | Controls |
|---|---|
| Home | Physical mic mute, Game Music, Ducking, game music level, headset/speakers/AirPods, Discord mute and deafen, playback keys, and audio reset. Hold Reset Audio for at least 0.75 seconds. |
| Outputs | Device pins, a previous/next WDM device picker with a separate select key, Windows volume keys, and navigation to Voicemod. |
| Voicemod | Clean/FX chat routing, voice changer toggle, preset and random voice, local voice monitoring, soundboard keys, bleep, Stop All Sounds, and mic mute. The bottom-center **Clean Mic** key restores the clean route for both chats and stops soundboard playback. |

**Ducking** shows **Game Music Off**, **Waiting for Music**, **Ready**, **Lowering Music**, or **Bypassed**. Press the key to toggle bypass. If a hardware key shows **Unavailable**, check that its expected device is connected and that the Windows name matches your local devices file. For AirPods, select the stereo playback device and use your physical microphone for chat.

To check the plugin’s connection from a PowerShell prompt, run `.\DeskAudio.exe --check` from the generated plugin directory while Potato is running. It prints the mixer details the keys use for status. The profile includes the standalone official Stop All Sounds action and a Multi Action that combines it with the local clean-mic route.
