# Audio routing

This layout uses Voicemeeter Potato. In the mixer UI, hardware inputs start at 1. In the Remote API, `Strip[0]` is the first hardware input and `Strip[5]`, `Strip[6]`, and `Strip[7]` are the three virtual inputs.

## Voicemeeter

Save your current mixer settings before adapting the layout. Start with a clean Potato profile or reserve the strips and buses below for these roles.

| Strip | Device | A2 | B1 | B2 | B3 |
|---|---|---|---|---|---|
| Hardware Input 1, `Strip[0]` | Physical microphone, WDM | Off | On | On | On |
| Hardware Input 2, `Strip[1]` | Voicemod virtual microphone, WDM | Off | Off | Off | Off |
| VAIO, `Strip[5]` | Windows and game playback | On | Off | Off | Off |
| AUX, `Strip[6]` | Dedicated music playback | On | Off | Off until Game Music is enabled | Off |
| VAIO3, `Strip[7]` | Discord playback | On | Off | Off | Off |

1. Select the physical microphone on Hardware Input 1 and label Hardware Input 2 **Voicemod FX**.
2. Select a stable wired output, such as the motherboard speakers, as **Hardware Out A1** using the WDM entry, and mute the A1 bus. A1 then only drives the engine's timing. Select your USB headset, speakers, or AirPods as **Hardware Out A2**, using the WDM entry. Use A2 for listening and leave B3 exclusive to Hardware Input 1. Set the same A1 device as `ClockDevice` in your devices file. See [why A1 is only a clock](#why-a1-is-only-a-clock). The [Potato manual](https://vb-audio.com/Voicemeeter/VoicemeeterPotato_UserManual.pdf#page=89) describes the output buses and driver buffers.
3. Use the routing table or paste [Clean-Routing.txt](../voicemeeter/Clean-Routing.txt) into the **Request for Button ON** field of a spare MacroButtons push button and press it once. The text applies the clean routing above after you assign the devices.
4. Load [MacroButtons.xml](../voicemeeter/MacroButtons.xml) through MacroButtons’ **Load Button Map** option. Save or export any map you already use before loading it. If you merge the maps manually, keep the same IDs for the programmed controls.
5. In Potato, use **Menu → Save Settings** to save your configured mixer preset. Enable Potato and MacroButtons at startup if you want the setup available when you sign in.

| MacroButtons slot | Remote API ID | Function |
|---|---:|---|
| 1 | 0 | Ducking bypass. State 0 enables ducking. |
| 2 | 1 | Game Music. F10 toggles AUX to B2. Starts off. |
| 3 | 2 | Restart Audio. F9 restarts the mixer engine. |
| 11 and 12 | 10 and 11 | Raise and lower the game-music baseline when used with the helper. |

### Why A1 is only a clock

Whatever device sits on A1 is Potato's master clock, and every bus follows its timing, including the virtual B1, B2, and B3 outputs. With the wireless headset on A1, the mixer sometimes turned robotic and crackly on every output at once during games, with no device events in Windows, and stayed that way until the audio engine restarted. A wired device on A1 gives the engine a hardware clock that does not depend on a radio link. Listening on A2 makes the headset a device that follows that clock instead of driving the whole engine. No strip sends to A1, and the bus stays muted, so nothing plays through the clock device.

The Stream Deck output keys switch A2. If you choose the clock device itself for listening, the plugin leaves A1 empty so that Potato runs on its internal master clock, then puts the clock device back on A1, muted, when you switch to another output. It does the same when the clock device is unavailable. Leave `ClockDevice` empty in your devices file to always run on the internal clock, which Potato uses whenever no A1 device is selected. Its latency is set by the clock buffer in **System Settings**.

If you use keyboard volume keys with Potato, select **Menu → Shortcut Key (Hook) → Hook Volume Keys (For Level Output A2)**. The A1 option moves the muted clock bus.

## Windows and apps

Open **Settings → System → Sound → More sound settings** to set the playback and recording roles. Right-click a device to set its default communications role separately.

| Setting | Device |
|---|---|
| Windows default playback | Voicemeeter Input |
| Windows default communications playback | Voicemeeter Input |
| Windows default recording | Voicemeeter Out B2 |
| Windows default communications recording | Voicemeeter Out B1 |
| Discord input | Voicemeeter Out B1 |
| Discord output | Voicemeeter VAIO3 Input |
| Game voice input when selectable | Voicemeeter Out B2 |
| Game playback | Voicemeeter Input |

In **Windows Volume Mixer**, set a dedicated music browser or player to **Voicemeeter AUX Input**. The original setup reserved Edge for music and kept Chrome on **Voicemeeter Input**. The per-app setting applies to every tab in that browser. Start playback in the app so it appears in the mixer. Check that the AUX meter moves before turning Game Music on.

## Voicemod

1. In **Voicemod → Settings → General**, turn off **Set Voicemod microphone as default**. Windows keeps B2 and B1 as the system input defaults. [Voicemod default microphone guide](https://support.voicemod.net/hc/en-us/articles/5406048783506-Voicemod-s-Microphone-as-your-default-device)
2. In **Settings → Audio**, use **Voicemeeter Out B3** as input and **Voicemeeter Input** as the local output.
3. Select **Micrófono (Voicemod)** or its localized equivalent on Potato Hardware Input 2. B3 must stay off on this strip to prevent a loop. The **FX in Chat** key switches B1 and B2 to this strip. **Clean Mic** restores the raw microphone path. [Voicemod and Voicemeeter routing guide](https://support.voicemod.net/hc/en-us/articles/4411297693074-How-to-Configure-Voicemod-through-Voicemeeter-and-OBS)
4. Keep Voicemod running for effects. Use **Hear Myself** with headphones when you want to monitor the effect. The physical mic mute also mutes the B3 feed, while the independent Voicemod soundboard remains available in FX mode.

## Ducking and checks

The helper monitors Hardware Input 1 after the gate and mute. It adjusts only `Strip[6].GainLayer[6]`, the AUX-to-B2 layer. The supplied [Ducking.ini](../src/ducking/Ducking.ini) uses a −30 dBFS trigger, −40 dBFS release threshold, 100 ms attack, 300 ms hold, 700 ms release, and 13 dB reduction. [BroadcastVolume.txt](../src/ducking/BroadcastVolume.txt) stores the baseline B2 music gain. Lower it before an initial sound check if your music source is loud. The Stream Deck level keys adjust it in 2 dB steps.

**My Music −/+** adjusts `Strip[6].GainLayer[1]`, the AUX-to-A2 listening level. **Game Level −/+** sets the baseline for `Strip[6].GainLayer[6]`, the AUX-to-B2 broadcast level. Game playback reaches A2 from the VAIO strip.

**Game Mic** controls the B2 sends on the two voice strips. Muting it turns off both sends, keeps the Discord B1 route available, and allows any active ducking to release back to the baseline. The separate AUX-to-B2 send stays on when **Game Music** is enabled. In **FX in Chat**, Voicemod clips also stay out of the game while Game Mic is muted because the clips and processed mic share the same strip. Discord can still receive them through B1. See the [optional push-to-talk setup](stream-deck.md#optional-game-push-to-talk) for the three microphone modes.

**Mic** mutes the physical microphone strip, including its B3 feed to Voicemod. Ducking also releases while this mute is active. The independent Voicemod soundboard remains available on any chat bus receiving the Voicemod strip. **FX in Chat** and **Clean Mic** preserve whether either voice strip is allowed to send to B2.

1. With Game Music off, check your mic on both B1 and B2 and check that music only reaches A2.
2. Turn Game Music on during a local test. Check that AUX also reaches B2 and that speaking lowers only the B2 music. The Deck shows **Waiting for Music**, **Ready**, or **Lowering Music** as the signal and gain change.
3. With music on B2, mute **Game Mic**. Check that the voice still reaches B1, B2 only carries the music, and the Ducking key shows **Game Mic Muted**. Unmute it, speak, and check that ducking resumes.
4. Repeat in **FX in Chat** with a short local soundboard test. Check that **Clean Mic** preserves the Game Mic setting. Test the global **Mic** key separately to check that it mutes your voice in both chats.
5. If AirPods lag, compare the same sound with the USB headset while keeping the mixer in the path. Then compare direct AirPods playback in the game to separate Bluetooth delay from the mixer’s interaction with the device. A variable delay of a second or more merits investigation of the playback path. Voicemod processes microphone audio in this layout. [Windows Bluetooth audio profiles](https://learn.microsoft.com/en-us/windows-hardware/drivers/bluetooth/bluetooth-classic-audio)
