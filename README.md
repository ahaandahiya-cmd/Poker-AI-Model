# Tellbook Poker AI Studio

[Download the Windows installer](https://github.com/ahaandahiya-cmd/Poker-AI-Model/releases/latest/download/Tellbook-Setup.exe)

Tellbook is a dark-themed Windows desktop poker game with a trainable local model. Play with practice points against the AI, with another person, or at a three-seat table with both. The installer includes the application and its initial model. Local play and training work offline. A LAN game connects directly to the host PC.

## Install and launch

1. Download **Tellbook-Setup.exe** from the link above and choose **Install Tellbook**.
2. Open a **new** Command Prompt or PowerShell window and type `tellbook`.
3. Click the window's **X** to hide the table. The tray icon indicates that Tellbook is still running. Type `tellbook` again to reopen the same match.
4. Type `quit` to save and stop. `tellbook quit` does the same thing if another command already uses the name `quit`. Type `tellbook status` to check whether the engine is running. In Task Manager, the process is **Tellbook.Studio.exe**.

The per-user installer adds its directory to your user PATH and registers **Tellbook Poker AI Studio** in Windows Installed apps. Uninstalling keeps the trained model. Windows 10 or 11 with .NET Framework 4.8 is recommended.

## Play

**Play table** starts a 20-hand heads-up Kuhn poker match with the AI. The deck contains a Jack, Queen and King. Each player receives one card and antes one point. Check or bet one. Facing a bet, call or fold. At showdown, the highest remaining rank wins the pot. The opening seat rotates.

**Multiplayer** seats two people and optionally the AI. Leave the AI seat unchecked for human versus human. The three-seat variant adds an Ace to the deck, deals one private card to each seat and leaves one undealt. After the first bet, every other seat gets a turn to call or fold.

- **Pass and play** hides the card between turns. Pass the screen to the named player, then select **Reveal my card**.
- **Host on LAN** shows an address with a port and a room code. On the second PC, open **Multiplayer**, enter both values, and choose **Join on LAN**. Both PCs must be able to reach each other. An isolated guest Wi-Fi network can block the connection. Use a trusted LAN. The room protocol uses plain TCP. The host handles dealing, turn order and scoring, and sends each seat its own view.
- The host advances completed LAN hands. The room lasts while the host process is running. Minimizing to the tray retains the room.

## How the model learns

The standalone checkpoint **Tellbook.model.xml** starts with 30,000 heads-up self-play deals and 5,000 three-seat deals. Heads-up strategy uses counterfactual regret minimization over all six ordered deals. Bets with a Jack arise from self-play. In **Model lab** you can compare opening and second-seat bet probabilities.

During heads-up play, five opponent policies estimate the other player's tendencies from observed actions. Updates incorporate cards revealed at showdown and marginalize over cards concealed by folds. The AI combines its self-play strategy and a response to the current opponent. In three-seat games, a separate chance-sampled regret learner supplies the base strategy and observed calling tendencies affect its low-card bets. The three-seat strategy has no claimed equilibrium guarantee.

Closing the window keeps the engine in the notification area. Every three seconds while hidden it runs a small self-play batch in both games. It also recomputes heads-up responses against the population estimated from human play. These rehearsed decisions influence early moves in later matches. Practice does not inflate the human hand count. Training updates a strategy; an individual batch or match can produce a lower score.

Completed AI hands save immediately. Background training checkpoints approximately every 15 seconds and saves on normal quit. Ending the task can lose work since the latest checkpoint. The normal model path is `%LOCALAPPDATA%\Tellbook\model-v1.xml`. Previous Tellbook checkpoints remain readable. On a restricted PC, a writable folder beside the executable can serve as a fallback. Each Windows account trains its own model. LAN learning is saved by the host.

## Build and test

From the repository root in Windows PowerShell:

```powershell
.\build.ps1 -Test
```

The build uses the .NET Framework compiler included with Windows, creates the initial model from self-play, and embeds the payload in **dist/Tellbook-Setup.exe**. The verification suite checks the heads-up strategy against every pure best response, plays full matches through the desktop and room engines, tests loopback TCP with private seat views and duplicate moves, and exercises the packaged launcher, hide, background training, reopen and quit lifecycle. Set `TELLBOOK_DATA_DIR` to use a separate writable model directory.

The model design draws on Todd W. Neller and Marc Lanctot's *An Introduction to Counterfactual Regret Minimization*, especially its Kuhn poker example.

## Studio settings and commercial distribution

Open **Studio settings** for app updates, optional community contributions, model updates and Coach Pass activation. The publisher can sell Coach Pass codes for local CSV reviews of the current solo match. Each reviewed decision includes its frequency under the current self-play baseline. A low frequency can represent a deliberate bluff. The publisher sets prices and fulfils purchases through its chosen storefront.

See [publisher operations](ops/README.md) to configure hosting, fulfil orders, release new versions and evaluate model candidates. See [gameplay privacy](PRIVACY.md) for the data sent when sharing is enabled.
