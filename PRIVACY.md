# Tellbook gameplay data

Solo and multiplayer games run locally. The local model records strategy weights and counters. Its learning continues when you close the window. Type `quit` to save and stop it.

## Optional community learning

Sharing is off on a fresh install. In **Studio settings**, choose **Contribute my future solo decisions** to participate. Each group of 64 completed solo hands produces 24 counters: two action choices for each of three card ranks and four betting situations. These counters include the contributor's own rank, even for a folded hand. The app sends the counters and a random, single-batch receipt ID. Names, account details, room codes, raw hand histories and multiplayer hands are excluded.

The app queues at most eight completed batches locally and drops batches older than 30 days before sending. Turning sharing off clears pending counts and batches. An upload already in progress can finish. Once accepted, a batch is added to pooled totals and cannot be distinguished for individual withdrawal. There is no gameplay contributor account.

The collector retains receipt IDs for retry protection and keeps daily pooled totals. On submission it removes receipts older than 35 days and totals older than 180 days. The training query excludes totals outside its rolling 180-day window even during inactivity. Only sufficiently large pools from completed weeks are made available to training. The network provider receives ordinary connection metadata such as an IP address when a request is made.

## Updates, purchases and coaching

App updates open the official GitHub release page. Refreshing a community model or opening the store requests configuration from GitHub. A configured storefront handles checkout under its own policies. Redeeming a Coach Pass sends its code and a random installation identifier to the publisher's service. It does not enable gameplay sharing. The service stores a digest of the code and its activation identifier. Exported match reviews stay in the file you choose.

The project owner manages releases and the data service. For support, use the repository's Issues page. Keep purchase codes and private information out of public issues.
