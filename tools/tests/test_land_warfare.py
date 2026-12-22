import copy
import importlib.util
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location('land_warfare', ROOT / 'integration/land-warfare/land_warfare.py')
land = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(land)

KEPT = {'US', 'France', 'UK', 'NewZealand'}  # nations forces.json leaves as the campaign has them


class LandWarfareTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.theatres = land.read('theatres.json')
        cls.forces = land.read('forces.json')

    def test_everything_this_folder_can_check_without_the_game(self):
        self.assertEqual(land.check_all(), [])

    def test_fronts_compile_to_the_published_land_keys(self):
        for name, plan in self.theatres['campaigns'].items():
            published = json.loads((land.PUBLISHED / name).read_bytes())
            made = land.dcm_land_keys(self.theatres, plan)
            self.assertEqual(made, {key: published[key] for key in land.LAND_KEYS}, name)

    def test_start_line_hands(self):
        line = [[0, 0], [10, 0]]  # walking north along the prime meridian
        self.assertEqual(land.hand_of(line, 5, -1), 'left')
        self.assertEqual(land.hand_of(line, 5, 1), 'right')

    def test_a_division_behind_enemy_lines_is_refused(self):
        theatre = copy.deepcopy(self.theatres['theatres']['korea'])
        theatre['divisions'][0] = ['blue', 'infantry', 39.5, 126.0]
        problems = land.check_theatre('korea', theatre)
        self.assertEqual(len(problems), 1)
        self.assertIn('enemy side of the line', problems[0])

    def test_a_second_front_is_refused_until_grids_can_be_built(self):
        with self.assertRaises(ValueError):
            land.dcm_land_keys(self.theatres, {'theatres': ['korea', 'high-north']})

    def test_only_the_three_force_lists_change(self):
        release = land.release_123()
        for name in self.theatres['campaigns']:
            before = json.loads(release.build(name))
            after = json.loads(land.campaign_bytes(name, self.forces))
            self.assertEqual(list(before), list(after))
            for key in before:
                if key != 'ground':
                    self.assertEqual(before[key], after[key], f'{name} {key}')
            for key, value in before['ground'].items():
                if key not in land.SECTIONS:
                    self.assertEqual(value, after['ground'][key], f'{name} ground.{key}')
                    continue
                self.assertEqual(list(value), list(after['ground'][key]))
                for nation in KEPT:
                    self.assertEqual(value[nation], after['ground'][key][nation], f'{name} {key} {nation}')

    def test_apply_works_on_a_campaign_other_threads_have_edited(self):
        name = 'dynamic_campaigns/sest-world-regions-2028/campaign.json'
        data = json.loads(land.release_123().build(name))
        data['bases'].append({'id': 'another_threads_base', 'kind': 'Port', 'lat': 70.0, 'lon': 30.0})
        grid = land.dcm_land_keys(self.theatres, self.theatres['campaigns'][name])
        changed = land.apply(data)
        self.assertEqual(len(changed), 33)
        self.assertEqual(data['bases'][-1]['id'], 'another_threads_base')
        self.assertEqual({key: data[key] for key in land.LAND_KEYS}, grid)
        self.assertEqual(data['ground'], json.loads(land.campaign_bytes(name, self.forces))['ground'])
        self.assertEqual(land.apply(data), [])
        with self.assertRaises(ValueError):
            land.apply({'ground': {'troops': {}}})

    def test_every_campaign_nation_is_listed_or_knowingly_kept(self):
        for name in self.theatres['campaigns']:
            data = json.loads((land.PUBLISHED / name).read_bytes())
            nations = {nation for side in data['sides'] for nation in side['nations']}
            self.assertEqual(nations - set(self.forces['nations']), KEPT, name)

    def test_every_claim_names_where_it_was_checked(self):
        for nation, sections in self.forces['nations'].items():
            for section in land.SECTIONS:
                for entry in sections[section]:
                    if entry['basis'] == 'in service':
                        self.assertIn('checked', entry, f"{nation} {entry['unit']}")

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
