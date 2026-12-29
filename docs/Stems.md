# Stem separation

Right-click a pad and choose **Stem separation**. Relay prepares its saved trim, reverse, speed, pitch, gain and fades locally. Opening the panel and clicking **Separate** are silent. No sound is sent to a live bus. Preview requires a connected monitor routed privately in your mixer.

## Choose a method

| Method | First stem | Remaining stem | When to use it |
|---|---|---|---|
| Sustain and percussion | Sustained tones | Short attacks | Separate an impact from a ringing tail. Works immediately. |
| Learn room noise | Foreground | Matching background noise | Select a passage containing only the unwanted sound. Works immediately. |
| Speech · DTLN | Mono speech | Surroundings and removed material | Recover spoken words from a noisy clip. Requires two local ONNX files. |
| Vocals · Kim Vocal 2 | Stereo vocal estimate | Accompaniment | Separate a vocal layer from a stereo mix. Requires one local ONNX file. |

For a noise profile, drag the waveform edges around 43 ms to 10 seconds of the unwanted sound by itself. A few tenths of a second is a good starting point. Ctrl + drag moves the selection. **Hear sample** lets you check the reference. If that section contains speech, the filter can remove parts of the voice.

Choose **Separate** and wait for review. The analysis runs in a separate, below-normal-priority process. **Pause** takes effect at a processing boundary. One neural inference can finish before the pause takes effect. If **Pause for app profiles** is enabled, separation also waits while one of your mapped applications is active. **Stop** cancels the job. Closing the panel discards unsaved estimates.

## Review and save

- Drag the review waveform to focus on a passage. The initial selection covers up to 12 seconds. **Entire clip** selects the full edit.
- Compare **Original**, each stem and **Stem mix**. Only a preview button starts listening. While a mix is playing, adjusting a fader restarts that private preview after a short pause. **Stop** cancels a pending restart.
- The faders affect **Stem mix**. Both at 0 dB reconstruct the prepared input. The lowest position mutes that stem. Use the mix to keep a little atmosphere under speech.
- Choose one output in **Keep the result**, then use **Save new pad** or **Export WAV**. **Save both stems** adds the two isolated parts to the source board in one undoable operation. Each new pad starts without a shortcut or linked voice.
- Saves and exports cover the full edited sound. The review range controls listening only. WAV files use stereo 32-bit floating-point PCM at 48 kHz. Relay applies a shared peak reduction to the two isolated stems if either exceeds full scale. A custom mix has its own peak protection.

The original pad stays intact. The residual is the prepared input minus the first estimate, which allows precise recombination before peak protection. Expect leakage between parts. A speech model can remove singing or incidental sounds. Neither model identifies a speaker or separates two people reliably.

## Optional model files

The app never downloads a model. Choose a method that works immediately, or obtain the exact files below yourself. Relay opens these models locally using the Windows [inbox Windows ML CPU runtime](https://onnxruntime.ai/docs/get-started/with-windows.html). It checks file sizes and SHA-256 digests before each run. Arbitrary ONNX graphs and repackaged weights are unsupported. Windows versions and components vary. If Windows ML cannot load a model, both built-in methods remain available.

### DTLN

Download both files from [Nils L. Westhausen’s DTLN repository](https://github.com/breizhn/DTLN/tree/1de1f15a8b5b7e1c44905618ff2ef70ca8277fbc/pretrained_model) into the same local folder. Keep the filenames. Choose **Speech · DTLN → Choose ONNX file** and select **model_1.onnx**.

| File | Bytes | SHA-256 |
|---|---:|---|
| [model_1.onnx](https://raw.githubusercontent.com/breizhn/DTLN/1de1f15a8b5b7e1c44905618ff2ef70ca8277fbc/pretrained_model/model_1.onnx) | 1,458,237 | 22b91cae3855e5a0620e66a917ca6c82c58db0e842c770f58d86751c5e8d4ae3 |
| [model_2.onnx](https://raw.githubusercontent.com/breizhn/DTLN/1de1f15a8b5b7e1c44905618ff2ef70ca8277fbc/pretrained_model/model_2.onnx) | 2,510,010 | e20c92f9233fccf29cddf86970d0d0161a03aebccc26d6f4d5639c4d5ec2e639 |

The [project README](https://github.com/breizhn/DTLN/blob/1de1f15a8b5b7e1c44905618ff2ef70ca8277fbc/README.md) licenses the project code under MIT and describes the pretrained models as baselines for other projects. Relay includes neither the weights nor a separate license grant for them. The files used for testing also matched GitHub’s blob identifiers a50a7d380d716b3bc616423026efc691ee596904 and 2db53a6e20edce6a7f1ef2e976029f54585629c0.

The [DTLN paper by Westhausen and Meyer](https://doi.org/10.21437/Interspeech.2020-2631) describes the two-stage speech enhancement network. Relay follows the [published inference contract](https://github.com/breizhn/DTLN/blob/1de1f15a8b5b7e1c44905618ff2ef70ca8277fbc/real_time_processing_onnx.py). It converts to 16 kHz, processes 512-sample frames every 128 samples, passes state between frames in each stage, flushes the overlap tail and returns a dual-mono estimate at 48 kHz. For a strongly phase-canceling or one-sided input it takes the stronger channel before processing.

### Kim Vocal 2

Choose **Vocals · Kim Vocal 2 → Choose ONNX file**, then select [Kim_Vocal_2.onnx from the pinned mirror](https://huggingface.co/seanghay/uvr_models/resolve/6f4fc0cfb0717c9033ffed12471a53008f145b20/Kim_Vocal_2.onnx). The [file entry](https://huggingface.co/seanghay/uvr_models/blob/main/Kim_Vocal_2.onnx) publishes the hash. Use the 66,759,214-byte file with SHA-256 ce74ef3b6a6024ce44211a07be9cf8bc6d87728cc852a68ab34eb8e58cde9c8b.

[KimberleyJensen’s statement about these specific weights](https://github.com/KimberleyJensen/kmdx-net_music-source-separation/issues/3) permits their use, including commercial use. Credit goes to KimberleyJensen for this model, [KUIELab for the MDX-Net architecture](https://arxiv.org/abs/2111.12203), and the [Ultimate Vocal Remover community](https://github.com/Anjok07/ultimatevocalremovergui#license) for sharing models and their operating parameters. UVR’s code license does not extend automatically to third-party model files. Relay redistributes no model weights.

The [documented model parameters](https://huggingface.co/aaatmy/uvr-mdx-net-onnx) require 44.1 kHz stereo. Relay computes a periodic Hann-window transform of 7,680 samples with a hop of 1,024. The model receives four real and imaginary channel planes, 3,072 frequency bins and 256 time columns. Relay reconstructs overlapping chunks with weighted overlap-add, crossfades their boundaries, applies the model’s 1.009 compensation and returns to the exact input length at 48 kHz.

## Limits and verification

Both input trim and rendered duration are limited to 120 seconds. Use **Edit sound** to save a shorter range before processing long files. The helper uses temporary PCM files under Relay’s cache and removes them after completion or cancellation. Model paths are retained only in the open panel.

The sustained/percussive method uses a stereo-linked time-frequency mask based on [Derry FitzGerald’s median-filter approach](https://www.dafx.de/paper-archive/2010/DAFx10/DerryFitzGerald_DAFx10_P15.pdf). The room-noise method estimates the selected passage’s average spectral power, then attenuates matching energy with a smoothed gain for each frequency.

From a Windows checkout with Visual Studio Build Tools, run the following command to build the helper in an isolated folder and run all checks except the simulated monitor.

~~~powershell
.\tests\StemTests.ps1 -LocalBuild -Offline -ModelFolder 'C:\Models\Relay'
~~~

After building Relay, run the full suite including simulated playback.

~~~powershell
.\tests\StemTests.ps1 -ModelFolder 'C:\Models\Relay'
~~~

Place the three files together in the indicated folder. The test runner reports skipped neural cases if files are absent. It never downloads weights. It generates a synthetic vocal-tract signal, hum, noise, tones and short attacks. Checks include exact lengths, residual recombination, cancellation, private playback, cache cleanup, float WAV export, offscreen controls and board undo. These fixtures measure implementation behavior. They do not predict the quality of separation on an arbitrary recording.
