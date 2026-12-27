import importlib.util
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location('sector_map', ROOT / 'integration/world-sandbox/sector_map.py')
sectors = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(sectors)

FOLDERS = [
    ROOT / 'integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028',
    ROOT / 'integration/dist/SEST_Integration/dynamic_campaigns/sest-world-regions-2028',
]


class GcoSectorMapTests(unittest.TestCase):
    """Dynamic Campaign Mod needs sectors.bin beside a campaign with fleets.

    Without it a Career has no fleet or sector commanders, and a ship
    requested at Captain is delivered but never sails to join the player
    (player report of 23 December 2026)."""

    def test_the_campaign_has_a_sector_map_that_fits_it(self):
        for folder in FOLDERS:
            self.assertEqual(sectors.check(folder), [], folder)

    def test_both_copies_are_the_same_bake(self):
        self.assertEqual(*[(folder / sectors.FILE).read_bytes() for folder in FOLDERS])

    def test_the_build_brings_it_back_after_a_from_scratch_delete(self):
        # tools/build_all.py --from-scratch removes the pack folders; the
        # builder then installs the committed bake (1.2.5 lost the file this way).
        import shutil
        import tempfile
        self.assertEqual((sectors.BAKED / FOLDERS[0].name / sectors.FILE).read_bytes(),
                         (FOLDERS[0] / sectors.FILE).read_bytes())
        with tempfile.TemporaryDirectory() as scratch:
            folder = Path(scratch) / 'dynamic_campaigns' / FOLDERS[0].name
            folder.mkdir(parents=True)
            shutil.copy(FOLDERS[0] / 'campaign.json', folder)
            shutil.copy(FOLDERS[0].parent / 'sea_regions_world.json', folder.parent)
            made = sectors.install(folder)
            self.assertEqual(made.read_bytes(), (FOLDERS[0] / sectors.FILE).read_bytes())
            campaign = json.loads((folder / 'campaign.json').read_text(encoding='utf-8-sig'))
            campaign['bounds']['latMax'] -= 1
            (folder / 'campaign.json').write_text(json.dumps(campaign), encoding='utf-8')
            with self.assertRaisesRegex(ValueError, 'Bake again'):
                sectors.install(folder)

    def test_every_fleet_region_is_a_sector(self):
        folder = FOLDERS[0]
        campaign = json.loads((folder / 'campaign.json').read_text(encoding='utf-8-sig'))
        made = sectors.SectorMap((folder / sectors.FILE).read_bytes())
        for fleet in campaign['fleets']:
            self.assertLessEqual(set(fleet['regions']), set(made.ids), fleet['id'])

    def test_a_request_port_and_the_default_post_have_sector_commanders(self):
        made = sectors.SectorMap((FOLDERS[0] / sectors.FILE).read_bytes())
        self.assertEqual(made.sector_at(13.44, 144.65), 'philippine_sea')   # Apra Harbor, Guam
        self.assertEqual(made.sector_at(19.5, 119.0), 'south_china_sea')    # Luzon Strait start

    def test_a_changed_region_is_caught(self):
        folder = FOLDERS[0]
        campaign = json.loads((folder / 'campaign.json').read_text(encoding='utf-8-sig'))
        regions = json.loads((folder.parent / campaign['seaRegions']).read_text(encoding='utf-8-sig'))
        made = sectors.SectorMap((folder / sectors.FILE).read_bytes())
        self.assertEqual(sectors.inputs_hash(campaign, regions), made.campaign_hash)
        regions['regions'][0]['areas'][0][0][0] += 1
        self.assertNotEqual(sectors.inputs_hash(campaign, regions), made.campaign_hash)

    def test_the_black_sea_is_named_on_the_black_sea(self):
        # Owner's screenshot of 26 December 2026: "BLACK SEA" stood on the Caspian.
        made = sectors.SectorMap((FOLDERS[0] / sectors.FILE).read_bytes())
        lat, lon = made.labels[made.ids.index('black_sea')]
        self.assertTrue(41 < lat < 46.5 and 28 < lon < 41.5, (lat, lon))
        for name, south, north, west, east in sectors.INLAND:
            inside = [i for i, (la, lo) in zip(made.ids, made.labels) if south < la < north and west < lo < east]
            self.assertEqual(inside, [], name)

    def test_an_unfinished_bake_is_caught(self):
        made = sectors.SectorMap((FOLDERS[0] / sectors.FILE).read_bytes())
        self.assertEqual(sectors.finish(made), [])     # nothing left to take out
        self.assertEqual(made.write(), (FOLDERS[0] / sectors.FILE).read_bytes())
        raster, at = bytearray(made.raster), (round((90 - 42) * 10) - made.row0) * made.cols + round((50.5 + 180) * 10) - made.col0
        raster[at] |= sectors.SEA_BIT
        made.raster = bytes(raster)
        self.assertEqual(len(sectors.finish(made)), 1)

    def test_the_turkish_straits_are_passages(self):
        campaign = json.loads((FOLDERS[0] / 'campaign.json').read_text(encoding='utf-8-sig'))
        self.assertEqual([s['name'] for s in campaign['straits']][:2], ['Bosporus', 'Dardanelles'])
        self.assertTrue(all(s['landLink'] for s in campaign['straits']))
        self.assertIn('Caspian Sea', [label['text'] for label in campaign['labels']])

    def test_the_shipping_canals_are_passages(self):
        campaign = json.loads((FOLDERS[0] / 'campaign.json').read_text(encoding='utf-8-sig'))
        self.assertEqual([s['name'] for s in campaign['straits']][2:], [
            'Suez Canal', 'Panama Canal', 'Kiel Canal', 'Corinth Canal', 'Oresund', 'Little Belt', 'Kanmon Strait',
            'Strait of Magellan', 'Kola Bay', 'Goulet de Brest'])
        traced = json.loads((ROOT / 'integration/straits/canals.json').read_text(encoding='utf-8'))['passages']
        self.assertEqual([s['points'] for s in campaign['straits']][2:], [p['passage'] for p in traced])
        self.assertTrue({'Suez Canal', 'Panama Canal', 'Kiel Canal'} <= {label['text'] for label in campaign['labels']})


if __name__ == '__main__':
    unittest.main()
