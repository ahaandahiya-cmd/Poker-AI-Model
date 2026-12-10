# Publisher operations

The repository owner controls releases, the storefront and production access. Use the connected repository and database in a future session for maintenance. GitHub Actions handles unattended verification and scheduled model evaluation.

## Set up the private service

Use a dedicated Supabase project. Run `ops/community.sql` and `ops/coach.sql` once, in that order, as its database owner. Set `collector` in the root `channel.json` to the project HTTPS origin and `publishable_key` to its public `sb_publishable_...` key. Keep the privileged key out of the app and repository. Confirm that the public Data API exposes the two submission/activation RPCs and the snapshot RPC. The private tables are administrator-only. The desktop app discovers this configuration as needed, including after installation.

The SQL limits the accepted payload, de-duplicates receipts, and caps ingestion at 2,000 batches per UTC day. Public clients can submit invented counters. Treat input as untrusted and review volume and held-out performance before promotion. If abuse occurs, the owner can revoke execution on `public.tellbook_submit(uuid,integer[])` from `anon`. This pauses community intake independently of local games.

To view volume as an administrator:

```sql
select day, sum(batches) as batches, sum(batches)*64 as contributed_hands
from tellbook_private.bucket group by day order by day desc;
```

## Sell the Coach Pass

Set the HTTPS `store_url` in `channel.json` to the publisher's own hosted checkout. The seller chooses pricing, account ownership, refunds and customer support. The app opens the storefront in the system browser. No payment details go through Tellbook. An empty storefront leaves the free game available.

For each fulfilled purchase, run the following in the private SQL editor, then deliver the returned one-time code privately to the buyer:

```sql
select tellbook_private.issue_coach_pass();
```

The buyer opens **Studio settings**, enters the code, and selects **Activate pass**. Activation is bound to a random local installation ID and can be retried on that installation. The activated desktop enables offline CSV review exports. Keep the customer-order mapping in the storefront. The original repository license applies to the distributed source. Local entitlement storage provides a convenience gate, not tamper-resistant DRM.

## Evaluate and promote a shared model

The **Evaluate community model** workflow runs weekly. It waits for 32 training batches and 12 held-out batches from completed UTC weeks. A batch contains 64 solo hands. The job fits opponent action frequencies and selects a bounded adjustment to the cold-start policy using the training portion. It exhaustively evaluates the six ordered deals and both seat assignments against the separately fitted held-out opponent. Promotion requires at least 0.003 extra expected points per hand against that estimate and exploitability of at most 0.02 points per hand. These metrics apply to heads-up Kuhn poker.

Select **Actions → Evaluate community model → Run workflow**, choose the main branch, and enable **promote** to publish a qualifying candidate. Players retrieve it with **Studio settings → Refresh model**. Returning `community-policy.json` to a previously reviewed revision rolls the community layer back on the next refresh. All revisions preserve local experience. Monitor performance against human opponents separately.

## Ship an app update

Change the three-part number in `VERSION`, update the source, and push to main. The Windows job builds the installer and runs the desktop, networking, installation and model tests. PostgreSQL tests validate the service and activation functions. After both jobs pass, the release job attaches the installer and its SHA-256 checksum to a new version tag. Existing tags are left intact. Players can open the latest release from Studio settings or with `tellbook update`. Quit the running app before installing.

The release archive is generated from source. A publisher who wants a Windows-trusted signature must supply their own signing identity and sign during the release build before checksums are computed.
