# Offline VST3 effects

Use an installed stereo effect to create a new pad. The original, live microphone and current route remain unchanged. You can scan, render and save with the audio engine disconnected. To audition a render, connect the monitor first. The comparison buttons send private previews to that monitor.

## Make a copy with effects

1. Open a pad's menu and select **VST3 effects**. Select **Choose trusted VST3…** and choose an installed Windows x64 effect. If a .vst3 opens as a folder, open **Contents → x86_64-win** and select the .vst3 file inside.
2. Check the path in the confirmation dialog. A plugin runs native code with your account's permissions. Select only a plugin you trust. Relay loads it into a separate process to contain ordinary crashes and timeouts. That process is not a security sandbox.
3. Choose **Effect mix** and **Extra tail**. A 100% mix keeps the processed signal, 0% keeps the source signal. Add a tail in seconds for reverb or delay. A tail extends the sound and can add silence. Up to 48 available automatable controls appear below the comparison buttons, with values normalized to percentages.
4. Choose **Render**. Compare **Original** and **Effect** privately. If the peak reaches full scale, reduce gain or mix and render again. The worker clamps samples beyond digital full scale. Nothing plays automatically.
5. Choose **Save as new pad**. To stack another effect, start again with that copy. The copy contains ordinary audio and works on machines without the plugin. Relay never adds plugin binaries or paths to an exported pack.

Close the panel or select **Cancel** to stop a worker. If a module crashes or hangs, choose another effect. The app scans only the file you explicitly select. It never searches installed plugin folders automatically, remembers plugin paths for startup or loads a plugin in the audio callback.

## Supported subset

The [native worker](../native/vst/Render.cpp) supports the first audio class of a Windows x64 VST3 module with a single stereo audio input and output, 32-bit floating-point processing and 48 kHz offline mode. It calls the processor with blocks of up to 512 frames and compensates up to ten seconds of fixed reported latency. Changing latency during a render fails the job. The extra tail can be 0–10 seconds. The input after trimming and output including edits and tail must each fit 128 MiB of stereo PCM, about 349 seconds.

The [desktop worker controller](../desktop/Vst/VstWorker.cs) renders the pad's trim, reverse, speed, pitch, fades and gain before processing. Monitor-only panning stays out of the copy. A fresh worker opens the effect for each scan or render. The desktop checks that the selected module still matches the inspected file, supplies the changed control values at sample zero and validates the output size and samples before enabling preview or save. Inspection times out after 15 seconds and the processing stage after 120 seconds. Closing the [panel](../desktop/Vst/VstPanel.cs) cancels the operation.

This first offline host does not implement plugin editor windows, MIDI, instruments, auxiliary buses, sidechains, program selection, host message objects, tempo maps or saved plugin state. The processing context reports a fixed 120 BPM. Some plugins need additional host interfaces or their own licensing UI. Those plugins may fail inspection, reject a render or ignore a parameter. No third-party effects are supplied.

## Build and regression test

Use Windows x64, PowerShell and Visual Studio 2022 Build Tools with Desktop development with C++. From the project root run the following.

~~~powershell
.\tools\Build-Vst.ps1
.\tests\VstTests.ps1
~~~

The [build script](../tools/Build-Vst.ps1) downloads only the [Steinberg VST3 interface archive at commit 4f547e8](https://github.com/steinbergmedia/vst3_pluginterfaces/tree/4f547e8e102b47de4a8b8aaf343c73b700786372) on the first build. It verifies the pinned SHA-256 digest before extracting headers into build/vst. The verified build/vst/api.zip cache enables subsequent builds offline. The script places RelayVst.exe and LICENSE-Steinberg.txt next to the Relay desktop executable. No third-party DLL is required by the worker itself.

The [test script](../tests/VstTests.ps1) compiles a [generated test plugin](../tests/VstFixture.cpp) into build/vst and runs the [desktop regression harness](../tests/VstTests.cs). The effect delays both channels by 17 samples, exposes a level parameter and has deliberate error modes. The test inputs are local synthetic samples. No microphone, live output, device configuration or third-party installed effect is involved.

All 13 automated checks passed with the generated Windows x64 effect. They verified sample-exact stereo and delay compensation, the final partial block, a changed parameter, wet/dry alignment, added tail, pad edits, incompatible layouts, invalid samples, delay changes, timeout, cancellation, containment of an unhandled native exception, a fresh render after the crash, changed module rejection and cleanup. Compatibility with individual third-party effects remains unverified.

## Steinberg VST3 interface notice

The [license file](../native/vst/LICENSE-Steinberg.txt) accompanies the worker. The upstream notice follows verbatim.

~~~text
MIT License

Copyright (c) 2026, Steinberg Media Technologies GmbH

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
~~~
