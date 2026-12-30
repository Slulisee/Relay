# Text to speech

Open **Text to speech** in the sidebar. Relay uses an installed Windows desktop speech voice, generates audio locally and lets you listen before you save a pad.

1. Choose **Blank**, **Welcome** or **Be right back** under **Choose template**. You can also type a phrase directly. Fill in any fields that appear below the text.
2. Select a Windows voice and speaking rate. **System default** uses the default desktop speech voice. If a desired voice is missing, verify that it is installed for Windows desktop speech. A voice available to another application may use a different speech API.
3. **Preview** sends the result only to the connected monitor. It never arms broadcast. You can make a pad while disconnected.
4. **Create pad** creates an editable sound with a searchable transcript. Previewing a phrase does not add a pad. Use the normal pad action when you intend to play it live.

## Reusable templates

Try this phrase.

```text
Welcome, {name}! {pause:500} Good luck in {game}, {name}.
```

Relay presents one field for each distinct name, so one value fills both occurrences of `{name}`. A field name starts with a letter and can include letters, digits and underscores, up to 32 characters. Use up to eight different fields. **Insert field** adds `{name}` at the cursor. Rename it in the text to create a different field.

**Pause 0.5 s** inserts `{pause:500}`. Set the number in milliseconds, up to 5,000 per pause and 30,000 in total. The actual pause includes natural phrasing by the selected Windows voice.

**Save template** stores the text with its placeholders, selected voice and speaking rate. Filled field values are omitted from the template. The saved pad contains the filled transcript, which travels with the sound in an exported pack. Review names and other personal details before sharing.

## Use a template inside a scene

Open [Scenes](Scenes.md#add-a-spoken-cue) and choose **Play sound → Use speech template**. Select the saved template or a starter phrase, fill in the fields and preview it in your headphones. **Add spoken cue** creates a sound in the library and places it at the selected time in the draft. Save the scene when it is ready. A change to the template or to your Windows voices leaves the saved recording intact.

## Pronunciations

Under **Pronunciation**, type a word or phrase in **Written word**, type a phonetic spelling in **Say instead** and choose **Save pronunciation**. For example, enter `FX` and `effects`. The synthesizer reads “effects” and the transcript keeps “FX”. The substitutions apply to every speech template, including blank drafts. Remove a rule with its × button.

Rules match complete words or phrases without regard to case. If two rules match at the same place, the longer phrase wins. Replacement text is processed once. Relay accepts 128 rules with up to 64 characters in the written phrase and 120 in its spoken form. The completed speech text must be between 1 and 3,000 characters, including after substitutions. Long phrases at very slow rates may exceed the clip length limit.

## Verification

[Speech.cs](../desktop/UI/Speech.cs) renders an in-memory 48 kHz mono stream and builds a stereo pad. Private playback and saving reuse the [offline draft code](../desktop/Caller/CallerPreview.cs).

[DesktopUiTests.cs](../tests/DesktopUiTests.cs) verifies field expansion, missing-value checks, pronunciation rules and localized controls. [SceneTests.cs](../tests/SceneTests.cs) checks actual speech rendering if a desktop voice is available, audible samples, private audition, saving the original transcript and template persistence after restart. Run `powershell -NoProfile -File .\tests\Test-DesktopUI.ps1 -WithScenes` after building the native release. This uses a synthetic audio endpoint and a separate library.
