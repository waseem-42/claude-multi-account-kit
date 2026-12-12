# Claude Code – one desktop icon per account (Windows)

This kit makes desktop icons like **"Claude Code - Work"** and **"Claude Code - Personal"**.
Each icon opens Claude Code signed in to a **different account**, and the accounts never mix.

## Download

**[⬇ Download New Claude Account.exe](https://github.com/waseem-42/claude-multi-account-kit/releases/latest/download/New-Claude-Account.exe)**
(Windows 10/11, nothing else to install)

Double-click it, add an account, open it, and type `/login`. See [below](#easiest-way-new-claude-accountexe) for details.

> **"Windows protected your PC"?** The exe is not code-signed, so SmartScreen may warn the first time.
> Click **More info → Run anyway**. If you'd rather not run a downloaded exe, you can build it yourself
> from the source in `exe-src/` (one command, see below) or use the PowerShell scripts directly.

## How it works

Claude Code stores its login and settings in the folder named by the environment variable
`CLAUDE_CONFIG_DIR` (normally `%USERPROFILE%\.claude`).
Each account gets its own folder:

| Shortcut                 | Runs                                   | Login stored in                   |
|--------------------------|----------------------------------------|-----------------------------------|
| Claude Code - Work       | `claude-launcher.ps1 work`             | `%USERPROFILE%\.claude-work`      |
| Claude Code - Personal   | `claude-launcher.ps1 personal`         | `%USERPROFILE%\.claude-personal`  |

The launcher (`claude-launcher.ps1`) does `$env:CLAUDE_CONFIG_DIR = "$HOME\.claude-<name>"`
and then opens a small menu where you pick a project folder (arrow keys, type to search,
paste a path). After that it starts `claude` in that folder.

The shortcut is a normal Windows `.lnk` file:

```
Target:   powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%USERPROFILE%\.local\bin\claude-launcher.ps1" <name> <color>
Icon:     %USERPROFILE%\.local\bin\icons\claude-<name>.ico
```

The icon is a coloured rounded square with a letter. `Add-ClaudeAccount.ps1` draws it with
.NET `System.Drawing`.

## Easiest way: `New Claude Account.exe`

Double-click **New Claude Account.exe**. If Claude Code is not installed, it offers to install it.
Then a window lists every account with its icon, whether it is signed in yet, and where its shortcuts are.

- **Add account…**: enter a name (it suggests `account1`, `account2`, … if you don't pick one). Pick the icon
  letter and colour, from 6 ready-made colours or **Custom…**. A live preview shows the icon. You can also
  add it to the Start Menu. Afterwards it offers to open the new account.
- **Open** (or double-click): starts that account. For a new account, pick **General chat**, type `/login`,
  and sign in with the account for that icon.
- **Edit icon…**: change the letter, colour or Start Menu option, and the login is kept. This also rebuilds a shortcut
  you deleted by mistake ("Missing" in the list).
- **Remove…**: deletes the account's shortcuts and icon. You can also tick a box to delete its login and chat history.
  That folder goes to the Recycle Bin, so you can get it back.
- **Show login folder**: opens `%USERPROFILE%\.claude-<name>` in Explorer.

The .exe has both scripts packed inside, so you can copy it to any PC by itself.
To rebuild it after you edit the scripts or `exe-src\*.cs`, run `powershell -ExecutionPolicy Bypass -File .\exe-src\build.ps1`.

## Setup (manual, with PowerShell)

1. Install Claude Code first (https://claude.com/claude-code). Then check that `claude` works in a terminal.
2. Put this folder anywhere, for example in Downloads.
3. Open PowerShell **in this folder** and run one line per account:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Add-ClaudeAccount.ps1 -Name ali
   powershell -ExecutionPolicy Bypass -File .\Add-ClaudeAccount.ps1 -Name work -Letter W -Color "#2E9E5B" -Accent Green
   ```

   - `-Name`   account name. It is used for the shortcut title and the config folder (required).
   - `-Letter` letter on the icon. The default is the first letter of the name.
   - `-Color`  icon colour in hex. If you leave it out, a colour is picked automatically.
   - `-Accent` highlight colour in the menu window: Cyan, Yellow, Green, Magenta, Red, Blue…
   - `-Color2` optional top colour of the icon gradient. The default is `-Color` made lighter.
   - `-StartMenu` also add the shortcut to the Start Menu. If you leave it out, an existing Start Menu shortcut is removed.

4. Double-click the new desktop icon, pick a project (or **General chat**), and type `/login`.
   Sign in with the account that belongs to that icon. You only need to do this once per icon.

## Notes

- Projects are listed from `%USERPROFILE%\ClaudeProjects` by default. To use other folders (you can have several), click
  **Project folders…** in the .exe. Or edit `%USERPROFILE%\.local\share\claude-launcher\settings.json`:

  ```json
  { "ProjectFolders": ["D:\\Projects", "E:\\Work"], "GeneralChatFolder": "D:\\Projects" }
  ```

  "+ New project" creates its folder in the first one. Updating the kit never overwrites this file.
- Removing an account: use **Remove…** in the .exe. To do it by hand, delete its desktop and Start Menu shortcuts, its `.ico`,
  `%USERPROFILE%\.local\share\claude-launcher\accounts\<name>.json`, and its `%USERPROFILE%\.claude-<name>` folder.
- The script saves each account's settings in `%USERPROFILE%\.local\share\claude-launcher\accounts\<name>.json`, so the
  .exe can show them when you edit. For accounts made before this file existed, the .exe reads the colour from the icon.
- Running the script again with the same name rebuilds that account's icon and shortcut. The login is kept.

## License

MIT, see [LICENSE](LICENSE). Not affiliated with Anthropic.
