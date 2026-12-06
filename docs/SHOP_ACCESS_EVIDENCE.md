# Shop access correction and evidence

The server now checks shop access before buying, selling, or consuming recipe
components. A living champion must be in their own fountain pool; a dead champion
may transact while waiting to respawn. The check runs on each request, so leaving
the pool takes effect immediately. Inventory grants performed directly by scripts
are unaffected.

## Sources and confidence

- Local map 11 content: `Constants.json` has `sp_RegenRadius = 1100`. Its map script
  creates fountains at blue `(394.76892, 461.57095)` and purple
  `(14340.419, 14391.075)`. The radius is explicitly regeneration data.
- Chronobreak donor: local inspected checkout `research/Chronobreak`, commit `6dcac298fb641547f69d4a9d8c5160165484e7a2`.
- Donor `Champion.ShopEnabled` is `InPool || ShopForceEnabled`;
  `SpawnPoint.Update` determines `InPool` using the team's fountain and
  `GlobalData.SpawnPointVariables.RegenRadius`. Both purchase and sale handlers
  require `ShopEnabled`. This is evidence for the donor's implementation, not
  proof that it exactly matches the 4.20 client/server.
- A February 2014 Riot red post, reproduced by Surrender at 20, describes buying
  an item while dead and undoing after revival. This supports purchase while dead
  before 4.20: https://www.surrenderat20.net/2014/02/red-post-collection-update-on-rengar_28.html
- Riot's 4.21 patch notes, reproduced by Nerfplz, describe the prior shop area as
  elongated toward top lane and change buying to the spawn platform. Therefore
  the original 4.20 shop boundary was not demonstrated to be a 1100-unit circle:
  https://www.nerfplz.com/2014/12/official-patch-421-notes-released.html

**Limitation:** the implemented circle is an approximation based on the available
fountain data. It corrects unrestricted shopping across the map; it does not
establish exact geometric fidelity to 4.20. Sale while dead follows the same shop
access rule as purchase; a separate historical Riot statement about sales was not
found. Map-specific shopping rules (for example ARAM lockout) are not implemented
by this change.

The local map 11 scene contains `orderShop01` and `chaosShop01` meshes, with
vertices/faces and model centers. These are rendering objects, with no explicit
shopping polygon or shopping-range attribute. Searches of map 11 content found
the regeneration radius and shop voice-over constants, but no shopping range.
The mesh bounds were not substituted for a gameplay access region. Other maps'
`ShoppingRangeClient`/`ShoppingRangeServer` values were not carried into map 11.

The local map 11 navigation grid is version 5.1, 295 by 296 cells with a 50-unit cell size. Its region table has hashed groups 3991942870, 694692527, 2981377429, and 0; the first three contain 5, 6, and 5 nonzero values. No mapping of these hashes to shop-access semantics was found. The implemented navigation cell flags have no shop flag. These observations do not establish that navigation data lacks shop information; its hashed regions remain unresolved.

## Verification scope

`ShopAccessTests` exercises the real item manager, inventory, stats and packet
serialization with an isolated champion and map. Fixtures do not initialize the
full game loop or connected clients. The added assertions cover:

- Own blue/purple fountain access and enemy-fountain denial.
- Radius offsets 1099, 1100 (inclusive), and 1101 units from blue fountain.
- Access revoked after moving to `(7500, 7500)` and restored on return.
- A real 100-gold purchase (+10 armor), component upgrade (50 additional gold,
  resulting +20 armor), and sale (75 gold), ending at 925 gold from 1000.
- Denied purchase, recipe upgrade and sale preserve gold, inventory identity and
  armor while outside the pool.
- Dead champion purchase and sale away from base, with access revoked when the
  dead flag clears at the same position.

Release verification: all 68 GameServerLibTests passed (0 failed, 0 skipped), including 7 ShopAccessTests cases. TRX: `work/league-sandbox/phase1-tests/phase1-library.trx`. MSTest warned that the legacy deployment item `Content` was absent under bin; the run passed.

Actual network clients, the original 4.20 shopping boundary, recall/respawn timing and map-specific restrictions remain outside these isolated tests.
