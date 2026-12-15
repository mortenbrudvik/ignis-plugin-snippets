# Snippets

An [Ignis](https://brudvik.com/ignis) plugin (`ignis.snippets`) that pastes text you use often, such as a signature or an address, from one plain text file. It needs Ignis 2.2.0 or later.

## Using it

Type `sn` in Ignis. The list shows every snippet in the order of the file, with a last row, "Edit snippets". Add text after `sn` to narrow it; it is matched as one phrase, ignoring case, so `sn work add` finds "work address" but `sn address work` does not. Names that equal the words come first, then names with a word that starts with them, then names that contain them, then snippets whose text contains them. The "Edit snippets" row is always last.

Each row shows the snippet's name, the first line of its text and, in the preview pane, the whole text.

| Key | Action |
| --- | --- |
| Enter | Paste the snippet into the window that was in front before Ignis opened |
| Alt+C | Copy the snippet to the clipboard without pasting |
| Enter on "Edit snippets" | Open snippets.txt in your text editor |

Each row shows the first line of the text, shortened to 100 characters, as its subtitle. The preview pane shows the text up to 20,000 characters. At most 100 snippets are listed; refine the search to find the others.

If Ignis cannot paste (for example there is no window to paste into), or cannot copy, Ignis shows its own "could not be done" notice. The clipboard is not changed. If you edit the file while the list is open, a row whose snippet changed or was removed fails the same way: type `sn` again to see the new list.

## The file

The snippets are in `snippets.txt` in the plugin's data folder, normally `%LOCALAPPDATA%\Ignis\PluginData\ignis.snippets\`. (The Microsoft Store build of Ignis may keep it under the package's `LocalCache` folder instead; "Edit snippets" opens the right one.) The first time you use the plugin the file is made, with a short explanation and two examples. It is never made again over a file that exists.

```
# Notes before the first snippet are never pasted.

## sig
Best regards,
Morten

## addr
Morten Brudvik
Street 1
0000 City
```

- A line that starts with `## ` (two hashes and a space) begins a snippet; the rest of the line is its name.
- Every line after it, up to the next `## ` line, is the text that is pasted. One blank line right after the name and one right before the next snippet are left out; other blank lines and the indentation are kept. Lines are pasted with Windows line endings (CRLF), whichever the file uses.
- `##` without a space, such as `##hashtag`, is ordinary text. A line with spaces before the `##` is text too. A tab may stand for the space (`##<tab>name`).
- Lines before the first `## ` line are notes.
- Two snippets may have the same name; both are listed, in file order.
- A search with several words finds the snippets that have every word, in any order, in the name or the text. At most 50 rows are shown, then a row saying how many more there are.
- A snippet too large for Ignis to hand over (about 3.5 MB once sent; non-ASCII characters count six bytes each) is listed as too large and is not pasted or copied.
- A snippet needs a name: a line that is only `##` (with or without a space or tab after it) is ordinary text of the snippet above it, or a note when it comes before the first header.
- A snippet with no text is listed but has nothing to paste.
- Save the file as UTF-8 (Notepad's default). A file in an older code page shows odd characters for letters like å and é.

Save the file and the next search sees the change; there is nothing to reload. The file is read again only when its last-write time or size changed.

If the file cannot be read, for example because another program has it open, or it is larger than 1 MB, the list shows one row saying so, and "Edit snippets" so you can fix it.

## Permissions

- `paste`: to paste the chosen snippet into the window that was in front.
- `clipboard`: for Alt+C on a very long snippet (shorter ones are copied by Ignis itself).

## What it reads and changes

- It reads `snippets.txt` and nothing else. It does not read the clipboard.
- It changes the clipboard only when you ask it to (Alt+C); a failed paste leaves it alone.
- It writes only once: it makes `snippets.txt` when there is none. It never changes or deletes a file that exists, so edit it only in your editor.
- Snippet text is never written to the logs.
- Uninstalling the plugin does not delete the data folder, so your snippets stay on the PC.

## Settings

None.

## Building and releasing

The plugin is built with the Ignis Plugin SDK (`Ignis.Plugins.Sdk` 1.1.0) as a Native AOT executable.

```
dotnet build
dotnet test tests/Ignis.Plugin.Snippets.Tests
dotnet publish -c Release
```

`dotnet publish -c Release` writes the plugin's ZIP to `bin/Release`. To release, set `version` in `plugin.json` and push a tag that is `v` plus that version, for example `v1.0.0`. The Release workflow checks the tag against `plugin.json`, publishes, attests the ZIP's origin and creates a GitHub release with the ZIP.

## Licence

MIT, copyright Morten Brudvik.
