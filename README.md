# Voicemeeter and Stream Deck setup

A Windows audio setup for separate Discord and game-chat mixes, optional music in game chat, and one-key switching between headphones, speakers, and AirPods. Voicemod sits on the microphone path and can be switched into both chat mixes from the Stream Deck.

## What’s included

- [Audio routing and Windows defaults](docs/audio-routing.md), including the exact Potato strips, buses, Voicemod settings, and verification steps.
- [Stream Deck build and install guide](docs/stream-deck.md) and a [ready-to-import profile for the 15-key Stream Deck](profiles/Desk%20Control.streamDeckProfile).
- [Stream Deck plugin and artwork source](src/deck), [ducking helper source and settings](src/ducking), and the [MacroButtons profile](voicemeeter/MacroButtons.xml).
- [Example device names](Devices.example.psd1) and a [clean routing script](voicemeeter/Clean-Routing.txt).

## How audio flows

| Source | Where it goes |
|---|---|
| Windows, games, and everyday browser playback | Voicemeeter Input → A2 listening device |
| Discord playback | Voicemeeter VAIO3 Input → A2 listening device |
| Dedicated music player or browser | Voicemeeter AUX Input → A2, plus B2 when Game Music is on |
| Physical microphone | B1 for Discord, B2 for game chat, and B3 as the isolated feed to Voicemod |
| Voicemod effects and soundboard | B1 and B2 while **FX in Chat** is selected |

Game Music starts off. With the game mic live, speaking lowers music sent to **B2** by up to 13 dB while the A2 listening level stays steady. **Game Mic** mutes the game voice feed and pauses ducking while music continues at its configured volume. **Mic** mutes the physical microphone for both chats. **Clean Mic** on the Voicemod page returns chat to the physical mic and stops soundboard clips.

Use **My Music −/+** on Outputs to adjust music in your A2 listening mix and **Game Level −/+** on Home to adjust the music in B2. With the optional push-to-talk configuration, **Game Mic** cycles through **Hold V**, **Always Open**, and **Disabled**. [Stream Deck controls and setup](docs/stream-deck.md#optional-game-push-to-talk)

## Build

Use 64-bit Windows, PowerShell 7, and the 64-bit .NET Framework compiler included with Windows. Install [Voicemeeter Potato](https://vb-audio.com/Voicemeeter/potato.htm), [Stream Deck](https://www.elgato.com/en/downloads), and [Voicemod](https://www.voicemod.net/) for the full setup. Install the [Discord](https://marketplace.elgato.com/product/discord-e3559f36-d31d-4529-ab1f-739955e2ac7a) and [Voicemod](https://marketplace.elgato.com/product/voicemod-ec172e17-7e9a-43a5-841f-2d91a87589d5) Stream Deck plugins through Marketplace.

```powershell
Copy-Item Devices.example.psd1 Devices.local.psd1
# Fill in the exact WDM names from your system in Devices.local.psd1.
pwsh -NoProfile -File .\Build.ps1
```

The build produces the profile, the local Stream Deck plugin, and the ducking helper in `dist`. Follow the [installation steps](docs/stream-deck.md) to use them. The public profile includes empty voice and sound slots you can assign from your own Voicemod library.
