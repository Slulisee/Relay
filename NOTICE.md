# Relay · Component notices

Relay's source code, factory effects generator and default neural color profiles are distributed under the MIT license. See LICENSE. The installer does not include third-party sound packs, recorded voices or a copy of Voicemeeter.

- Windows, Windows Media Foundation, Windows Speech, Windows SQLite, WASAPI, WinMM and XInput are provided by the operating system. Some media features require Microsoft's Media Feature Pack on Windows N editions.
- The optional Voicemeeter adapter talks to an existing installation through the [Voicemeeter Remote API](https://github.com/vburel2018/Voicemeeter-SDK). Voicemeeter, VB-CABLE and their drivers are separate products of VB-Audio. Relay does not install their DLLs or change the device defaults.
- If Windows cannot decode an imported file, Relay can run an existing FFmpeg executable on the user's PATH. FFmpeg is an independently distributed project. Its licensing depends on the selected build. [FFmpeg project](https://ffmpeg.org/)
- The VST3 helper uses Steinberg interface definitions under the [Steinberg MIT license](native/vst/LICENSE-Steinberg.txt), also included in the download. No third-party effects are bundled.
- [Stem separation](docs/Stems.md) uses built-in processing or Windows ML with separately acquired model files. DTLN and Kim Vocal 2 weights are not part of this package or covered by Relay's MIT license. Their sources and license information are in the guide.
- The media, voice profiles and packs you add remain separate from the software license. Share only material for which you have permission.

This independent project is maintained by Slulisee and is unaffiliated with VB-Audio, Microsoft, Discord or any game studio.
