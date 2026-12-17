# Sources found for the author-supplied photos (17 Dec 2026)

`docs/mno/permissions/PHOTOS-SOURCE-SEARCH.md` lists the 21 photos in
`added/` that have no creator, licence or source page, so the public edition
leaves them and their 24 profile pictures out. On 17 Dec each file's SHA-1
was looked up on Wikimedia Commons (`list=allimages&aisha1=`), which finds a
Commons file only when the bytes are identical; a resized or re-saved copy is
not found, so "no match" does not mean the photo is not on Commons.

| File | Asset | Result |
|---|---|---|
| `FOB Salerno.jpg` | fob | **Match.** [File:Scr 080205-D-1852B-002.jpg](https://commons.wikimedia.org/wiki/File:Scr_080205-D-1852B-002.jpg): "Defense Dept. photo by Fred W. Baker III", source defense.gov news article 53019, public domain as a work of the US federal government (File page read 17 Dec). |
| `AN-MPQ-65.jpg` | mpq65 | no identical file |
| `DF-21.jpg` | df21 | no identical file |
| `Floating-dry-dock.jpeg` | drydock | no identical file |
| `KC-130J.jpg` | c130j | no identical file |
| `H225M-EC725.jpg`, `J-35.jpg` | caracal, j35 | not answered: Commons refused the cloud's requests (HTTP 429) |
| the other 14 | | not yet looked up |

To use the FOB Salerno credit, follow step 1 of PHOTOS-SOURCE-SEARCH.md:
fill `creator` ("Fred W. Baker III, U.S. Department of Defense"), `licence`
("Public domain (U.S. federal government work)") and `source_page` (the File
page above) for `FOB Salerno.jpg` in `added-photo-credits.csv`, run
`apply_added_photos.py`, rebuild, then take `fob` out of the public edition's
omissions: its three profile pictures (4tentgroup, nv_headquarters, FOB) and
the gallery entry are dropped by `integration/edition/gpt-20261130/content-audit.json`
and by the Gallery overrides in `integration/edition/overrides/Gallery/`, whose
BASIS entries will need merging. Not done in this pass, because it touches the
edition's records for three land-unit pictures.

The remaining lookups are best done from the owner's PC (reverse image search
as PHOTOS-SOURCE-SEARCH.md describes, or `tools/image-acquisition`), where
Wikimedia does not rate-limit the requests.
