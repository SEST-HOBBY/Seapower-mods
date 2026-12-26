import copy
import importlib.util
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location('land_warfare', ROOT / 'integration/land-warfare/land_warfare.py')
land = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(land)
sys.path.insert(0, str(ROOT / 'integration/world-sandbox'))
import land_map  # noqa: E402

# Nations forces.json leaves as the campaign has them; the African five are chosen in world-sandbox/africa_antarctica.py.
KEPT = {'US', 'France', 'UK', 'NewZealand', 'Algeria', 'Kenya', 'Morocco', 'Nigeria', 'South_Africa'}


class LandWarfareTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.data = land.read('theatres.json')
        cls.forces = land.read('forces.json')
        cls.campaign = json.loads(land.CAMPAIGN.read_text(encoding='utf-8-sig'))

    def test_the_data_is_consistent(self):
        self.assertEqual(land.check_land(self.data) + land.check_campaign(self.campaign, self.data), [])
        self.assertEqual(land.check_forces(self.forces) + land.check_units(self.forces), [])

    def test_the_campaign_carries_this_land_war(self):
        # The campaign takes the new land war together with its land grid, and
        # that needs the game's heightmap (land-bake/README.md).
        if not land_map.own_countries(self.campaign):
            self.skipTest('the campaign still has the land war of MNO 1.2.8: bake, then build_regions.py')
        self.assertEqual(land.check_all(), [])

    def test_the_grids_country_list_is_the_one_made_here(self):
        committed = json.loads(land_map.COUNTRIES.read_text(encoding='utf-8'))
        self.assertEqual(committed, land.dcm_countries(self.data))

    def test_both_sides_have_formations_on_every_front_fought_from_the_start(self):
        for key, front in land.fronts(self.data).items():
            if not front['fromStart']:
                continue
            here = [f for f in self.data['formations'] if land.front_at(self.data, *f['at']) == key]
            self.assertEqual({land.owner(self.data, f['nation']) for f in here}, {'blue', 'red'}, key)

    def test_wrong_data_is_refused(self):
        def problems(change):
            data = copy.deepcopy(self.data)
            change(data)
            return land.check_land(data)
        self.assertTrue(problems(lambda d: d['formations'][0].update(type='cavalry')))
        self.assertTrue(problems(lambda d: d['formations'][0].update(host='Atlantis')))
        self.assertTrue(problems(lambda d: d['fronts']['front01'].update(attacker='Atlantis')))
        self.assertTrue(problems(lambda d: d['fronts']['front01']['lands'].append('Atlantis')))

    def test_a_port_that_is_not_the_campaigns_is_refused(self):
        campaign = copy.deepcopy(self.campaign)
        port = land.fronts(self.data)['front01']['ports']['blue'][0]
        campaign['bases'] = [base for base in campaign['bases'] if base['id'] != port]
        with self.assertRaises(ValueError):
            land.apply_land(campaign)

    def test_apply_changes_the_land_war_and_the_ground_forces_only(self):
        data = copy.deepcopy(self.campaign)
        data['bases'].append({'id': 'another_threads_base', 'kind': 'Port', 'lat': 70.0, 'lon': 30.0})
        before = copy.deepcopy(data)
        land.apply(data)
        self.assertEqual({key for key in data if data[key] != before.get(key)} - {'ground'}, set())
        land.apply_land(data)
        self.assertEqual({key for key in data if data[key] != before.get(key)} - {'ground'},
                         {key for key in land.LAND_KEYS if data[key] != before.get(key)})
        for key, value in before['ground'].items():
            if key not in land.SECTIONS:
                self.assertEqual(value, data['ground'][key], key)
            else:
                for nation in KEPT:
                    self.assertEqual(value[nation], data['ground'][key][nation], f'{key} {nation}')
        self.assertEqual({key: data[key] for key in land.LAND_KEYS}, land.dcm_land_keys(self.data))
        self.assertEqual(land.apply(data), [])
        with self.assertRaises(ValueError):
            land.apply({'ground': {'troops': {}}})

    def test_the_korean_grid_keeps_its_cells(self):
        # Saves name land cells by their place in the grid, counted from this point.
        self.assertEqual(self.data['grid']['origin'], [38, 127])

    def test_every_campaign_nation_is_listed_or_knowingly_kept(self):
        nations = {nation for side in self.campaign['sides'] for nation in side['nations']}
        self.assertEqual(nations - set(self.forces['nations']), KEPT)

    def test_every_claim_names_where_it_was_checked(self):
        for nation, sections in self.forces['nations'].items():
            for section in land.SECTIONS:
                for entry in sections[section]:
                    if entry['basis'] == 'in service':
                        self.assertIn('checked', entry, f"{nation} {entry['unit']}")
        for formation in self.data['formations']:
            self.assertTrue(('page' in formation and 'find' in formation) or 'basis' in formation, formation['name'])

    def test_source_check_reads_the_named_article(self):
        forces = {'nations': {'X': {'garrisons': [{'unit': 'a', 'basis': 'in service', 'page': 'P', 'find': 'Leopard'}],
                                    'airDefence': [{'unit': 'b', 'basis': 'in service', 'page': 'Q', 'find': 'S-400'}],
                                    'troops': [{'unit': 'c', 'basis': 'stand-in'}]}}}
        found, missing = land.check_sources(forces, fetch={'P': 'the leopard 2A4', 'Q': 'nothing'}.__getitem__)
        self.assertEqual([entry['unit'] for _, _, entry in found], ['a'])
        self.assertEqual([entry['unit'] for _, _, entry in missing], ['b'])

    def test_census_counts_every_mission_once(self):
        result = land.census()
        names = [mission['mission'] for mission in result['missions']]
        self.assertEqual(len(names), len(set(names)))
        self.assertGreaterEqual(len(names), 73)
        self.assertTrue(any(mission['enemy'] for mission in result['missions']))


if __name__ == '__main__':
    unittest.main()
