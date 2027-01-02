import copy
import importlib.util
import json
import re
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
        self.assertTrue(land_map.own_countries(self.campaign))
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

    def test_every_army_can_raise_divisions(self):
        """What Expanded Ground Forces asks of a nation: templates, a formation or
        reserve of its own, and a capital on the grid or else a home yard."""
        campaign = self.campaign
        war = campaign['landWar']
        placed = [d for r in war['regions'] for d in r['divisions'] + r['reinforcements']] + war['divisions']
        cities = [c for r in war['regions'] for c in r['cities']] + campaign['keyCities']
        capitals = {c['name'] for c in cities if c.get('tier') == 'capital'}
        home = {'South_Korea': 'Seoul', 'North_Korea': 'Pyongyang', 'Norway': 'Oslo', 'Sweden': 'Stockholm',
                'Finland': 'Helsinki', 'Denmark': 'Copenhagen', 'Estonia': 'Tallinn', 'Latvia': 'Riga',
                'Lithuania': 'Vilnius', 'Poland': 'Warsaw', 'Belarus': 'Minsk', 'Russia': 'Moscow',
                'RoC': 'Taipei', 'Japan': 'Tokyo'}
        for nation in self.data['armies']['nations']:
            with self.subTest(nation=nation):
                self.assertEqual(sum(t['nation'] == nation for t in campaign['divisionTemplates']), 5)
                self.assertIn(nation, {d['nation'] for d in placed})
                self.assertTrue(home.get(nation) in capitals or campaign['yards'].get(nation))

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

    def test_every_front_can_be_reached_by_sea(self):
        """Each side needs a naval base on a front's own shore, or no division sent
        by ship gets there; Karelia has no shore of Blue's, so its troops go by land."""
        bases = {b['id']: b for b in self.campaign['bases']}
        for key, front in land.fronts(self.data).items():
            near = [p for p in front['ports']['blue'] if land.front_at(self.data, bases[p]['lat'], bases[p]['lon']) == key]
            with self.subTest(front=key):
                self.assertTrue(near or key == 'karelia')
        # Taiwan's 168th Patrol Squadron at Su'ao came later (new_arrivals.AFTER_LAND).
        later = {"Su'ao Naval Base harbour"}
        for port, harbour in land.harbours(self.data).items():
            with self.subTest(port=port):
                self.assertTrue(bases[bases[port]['supplyFrom']]['depot'])
                self.assertFalse([f for f in self.campaign['forces'] if port in json.dumps(f)
                                  and f['name'] not in later], 'no ships of its own')

    def test_a_harbour_in_the_wrong_place_is_refused(self):
        def problems(change):
            data = copy.deepcopy(self.data)
            change(data['harbours']['home_pol_gdynia'])
            return land.check_land(data) + land.check_campaign(self.campaign, data)
        self.assertEqual(problems(lambda h: None), [])
        self.assertTrue(problems(lambda h: h.update(at=[24.6, 121.87])))
        self.assertTrue(problems(lambda h: h.update({'from': 'home_rus_severomorsk'})))
        self.assertTrue(problems(lambda h: h.update({'from': 'no_such_base'})))

    def test_american_divisions_embark_at_ports_the_campaign_has(self):
        """runtime/LandWarRules.cs names them; DCM would take Bahrain, the first by name."""
        code = (ROOT / 'integration/beta-feature-parity/runtime/LandWarRules.cs').read_text(encoding='utf-8')
        named = re.findall(r'"(us[ap]_\w+)"', code)
        self.assertEqual(len(named), 2)
        bases = {b['id']: b for b in self.campaign['bases']}
        for port in named:
            self.assertEqual((bases[port]['nation'], bases[port]['kind']), ('US', 'NavalBase'), port)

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
