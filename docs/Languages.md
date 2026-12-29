# Desktop languages

Open **Preferences → Appearance & language → Language**. Choose **System language**, **English**, **Deutsch**, **Français** or **Español**. Relay updates the desktop and tray immediately and saves the choice locally. With System language selected, Relay follows the Windows display language when it starts. An unsupported language falls back to English.

Changing the interface language does not change installed speech voices or recognition models. Choose a speech voice in **Text to speech** and a recognizer in **Discover**. Sound names, transcripts, board names, file paths and device names retain their stored values. Search operators such as `tag:`, `key:` and `board:` use the same syntax in every language. Windows dialogs, third-party effects, engine diagnostics and the browser remote may use their own wording.

The installer also offers English, German, French and Spanish. Its language selector is separate from the desktop preference. Windows and driver messages may follow your operating system.

## Maintaining translations

[Localization.cs](../desktop/UI/Localization.cs) applies the selected language to visible WPF captions, accessibility names, menu entries and tooltips. [Translations.cs](../desktop/UI/Translations.cs) contains rows in English, German, French and Spanish order. Additional tables live with the corresponding features, including Setlists, Voice lab, Library tools and Check B1. A vertical bar separates the four columns. A `{0}` placeholder represents a single dynamic value. Other brace expressions, including speech template fields, keep their original syntax.

Use `Ui.T`, `Ui.Note`, `Ui.Name`, `Ui.Btn` and `Loc.Tip` for interface text. Use `Loc.Raw` for a user label that must stay unchanged, even if it is also a command name. Keep protocol values, device identifiers, filenames and stored settings independent of the displayed string. Pass the original option to callbacks and translate only the caption.

Run `powershell -NoProfile -File .\tests\Test-DesktopUI.ps1`. The offscreen suite switches from English through German, French and Spanish and back to English. It checks localized accessibility names and setup text, confirms that a sound named “Save” retains its name, and renders visual samples of the board, preferences, routing and speech controls. Screens are stored under `build/ui-checks`.
