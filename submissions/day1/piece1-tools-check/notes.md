# Day 1, Piece 1: Tools check

## Environment

- OS: Windows 10 (build 19045)
- Editor/terminal: VS Code integrated terminal

## Installed tools and versions

| Tool        | Version              | Verified with      |
| ----------- | -------------------- | ------------------ |
| .NET SDK    | 10.0.404             | `dotnet --version` |
| Node.js     | v24.23.0             | `node --version`   |
| Git         | 2.56.1.windows.2     | `git --version`    |
| Angular CLI | 22.3.0 (npm 11.21.3) | `ng version`       |
| Claude Code | 2.1.337              | `claude --version` |

## What I learned

I set up and verified my full-stack environment with .NET 10, Node.js 24,
Git, Angular CLI and Claude Code, using version commands in the terminal.
I also learned to troubleshoot installation issues and configure PATH
environment variables on Windows.

## What would break this

- Wrong or mismatched tool versions (for example, Node older than 24 can't run
  `.ts` files natively)
- A missing PATH entry, so a command isn't found in a new terminal
- Incompatible dependencies between Angular CLI and Node
- Authentication problems with GitHub Copilot or Claude Code
