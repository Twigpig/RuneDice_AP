from test.bases import WorldTestBase

from ..CheckData import ENEMY_IDS, STAT_CHECKS
from ..Content import ENEMIES
from ..Items import FILLER, ItemCategory, item_table
from ..Locations import ALL_LOCATIONS
from ..LockerMap import LOCKERS
from ..Matching import item_lockers, location_lockers


class TestRuneDice(WorldTestBase):
    game = "Rune Dice"

    def test_every_pool_item_can_be_granted(self):
        """Every non-filler item in the pool has at least one locker id to unlock."""
        grantable = item_lockers()
        for item in self.multiworld.itempool:
            if item.player != self.player or item.name in FILLER:
                continue
            self.assertIn(item.name, grantable, f"{item.name} has no locker and cannot be granted")
            self.assertTrue(grantable[item.name], f"{item.name} has no locker id")

    def test_item_lockers_are_locker_ids(self):
        lockers = item_lockers()
        self.assertTrue(lockers, "no item has a locker mapping")
        for name, guids in lockers.items():
            self.assertTrue(guids, name)
            for guid in guids:
                self.assertRegex(guid, r"^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$")

    def test_class_lockers_are_class_presets(self):
        """Class items map to hero preset lockers, never to the leftover Relic - <Class> configs."""
        grantable = item_lockers()
        for name, data in item_table.items():
            if data.category != ItemCategory.class_ or name not in grantable:
                continue
            self.assertTrue(grantable[name], name)
            for guid in grantable[name]:
                locker_name = LOCKERS[guid]
                self.assertIn("Class ", locker_name, f"{name} maps to non-class locker {locker_name}")
                self.assertNotIn("Relic - ", locker_name, f"{name} maps to relic locker {locker_name}")

    def test_items_and_locations_do_not_share_lockers(self):
        """Granting an item must never complete a check."""
        item_guids = {guid for guids in item_lockers().values() for guid in guids}
        location_guids = {guid for guids in location_lockers(list(ALL_LOCATIONS)).values() for guid in guids}
        self.assertFalse(item_guids & location_guids)

    def test_enemy_ids_match_almanac(self):
        self.assertEqual(set(ENEMY_IDS), set(ENEMIES))
        self.assertEqual(len(set(ENEMY_IDS.values())), len(ENEMY_IDS))

    def test_stat_checks_are_real_locations(self):
        for name in STAT_CHECKS:
            self.assertIn(name, ALL_LOCATIONS)

    def test_generated_meta_locations_are_reportable(self):
        """Every generated meta milestone has a counter rule the client can read."""
        world = self.multiworld.worlds[self.player]
        active_meta = {name for name in world.location_table if name in ALL_LOCATIONS and name.startswith("Meta: ")}
        self.assertEqual(active_meta, set(STAT_CHECKS))

    def test_death_link_default_off(self):
        world = self.multiworld.worlds[self.player]
        self.assertFalse(world.fill_slot_data()["death_link"])


class TestRuneDiceDeathLink(WorldTestBase):
    game = "Rune Dice"
    options = {"death_link": True}

    def test_death_link_in_slot_data(self):
        world = self.multiworld.worlds[self.player]
        self.assertTrue(world.fill_slot_data()["death_link"])


class TestRuneDiceOptions(WorldTestBase):
    game = "Rune Dice"
    options = {
        "goal_location": "nearby_forest",
        "starting_class": "archer",
        "relic_pool": 0,
    }
