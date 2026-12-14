-- Extended locations across Base Game, Campaign DLCs, Digistruct Peak, and Headhunter Packs.
-- Exact UE3 persistent package names verified from Borderlands 2 CookedPCConsole / DLC Content folders.
-- Keeps 020_locations.sql and 021_locations_dlc.sql untouched so existing DB migrations stay valid.

-- ============================================================
-- BASE GAME (additional notable maps & slaughter arenas)
-- ============================================================
CALL bl2.upsert_location('SouthpawFactory_P',  'Southpaw Steam & Power',        'BASE', 'community_estimate');
CALL bl2.upsert_location('Dam_P',              'Bloodshot Stronghold',          'BASE', 'community_estimate');
CALL bl2.upsert_location('Caverns_P',          'Caustic Caverns',               'BASE', 'community_estimate');
CALL bl2.upsert_location('CraterLake_P',       'Sawtooth Cauldron',             'BASE', 'community_estimate');
CALL bl2.upsert_location('Ash_P',              'Eridium Blight',                'BASE', 'community_estimate');
CALL bl2.upsert_location('Sanctuary_P',        'Sanctuary',                     'BASE', 'community_estimate');
CALL bl2.upsert_location('RobotSlaughter_P',   'Ore Chasm',                     'BASE', 'community_estimate');
CALL bl2.upsert_location('CreatureSlaughter_P','Natural Selection Annex',       'BASE', 'community_estimate');
CALL bl2.upsert_location('BanditSlaughter_P',  'Fink''s Slaughterhouse',        'BASE', 'community_estimate');
CALL bl2.upsert_location('Grass_Cliffs_P',     'Thousand Cuts',                 'BASE', 'community_estimate');
CALL bl2.upsert_location('Luckys_P',           'The Holy Spirits',              'BASE', 'community_estimate');
CALL bl2.upsert_location('HypInterlude_P',     'Hero''s Pass',                  'BASE', 'community_estimate');
CALL bl2.upsert_location('Sanctuary_Hole_P',   'Sanctuary Hole',                'BASE', 'community_estimate');
CALL bl2.upsert_location('TestingZone_P',      'Digistruct Peak',               'BASE', 'community_estimate');

-- ============================================================
-- SCARLETT (additional maps)
-- ============================================================
CALL bl2.upsert_location('Orchid_Caves_P',         'Hayter''s Folly',               'SCARLETT', 'community_estimate');
CALL bl2.upsert_location('Orchid_Caves_Raid_P',    'Hayter''s Folly (Master Gee)',  'SCARLETT', 'community_estimate');
CALL bl2.upsert_location('Orchid_ShipGraveyard_P', 'The Rustyards',                 'SCARLETT', 'community_estimate');
CALL bl2.upsert_location('Orchid_SaltFlats_P',     'Wurmwater',                     'SCARLETT', 'community_estimate');
CALL bl2.upsert_location('Orchid_Spire_P',         'Magnys Lighthouse',             'SCARLETT', 'community_estimate');

-- ============================================================
-- TORGUE (additional maps)
-- ============================================================
CALL bl2.upsert_location('Iris_DL1_P',          'The Beatdown',                 'TORGUE', 'community_estimate');
CALL bl2.upsert_location('Iris_DL2_P',          'Pyro Pete''s Bar',             'TORGUE', 'community_estimate');
CALL bl2.upsert_location('Iris_DL2_Interior_P', 'Pyro Pete''s Bar (Raid)',      'TORGUE', 'community_estimate');
CALL bl2.upsert_location('Iris_DL3_P',          'The Forge (Crater)',           'TORGUE', 'community_estimate');
CALL bl2.upsert_location('Iris_Hub2_P',         'Torgue Arena',                 'TORGUE', 'community_estimate');

-- ============================================================
-- HAMMERLOCK (additional maps)
-- ============================================================
CALL bl2.upsert_location('Sage_Underground_P',  'Hunter''s Grotto',             'HAMMERLOCK', 'community_estimate');
CALL bl2.upsert_location('Sage_Cliffs_P',       'Candlerakk''s Crag (Cliffs)',  'HAMMERLOCK', 'community_estimate');

-- ============================================================
-- TINA (additional maps)
-- ============================================================
CALL bl2.upsert_location('Dark_Forest_P',       'The Forest (Dark Forest)',     'TINA', 'community_estimate');
CALL bl2.upsert_location('Docks_P',             'Unassuming Docks',             'TINA', 'community_estimate');
CALL bl2.upsert_location('Mines_P',             'Mines of Avarice',             'TINA', 'community_estimate');
CALL bl2.upsert_location('TempleSlaughter_P',   'Murderlin''s Temple (Arena)',  'TINA', 'community_estimate');
CALL bl2.upsert_location('CastleExterior_P',    'Hatred''s Shadow',             'TINA', 'community_estimate');

-- ============================================================
-- LILITH (additional maps)
-- ============================================================
CALL bl2.upsert_location('BackBurner_P',        'The Backburner',               'LILITH', 'community_estimate');
CALL bl2.upsert_location('Helios_P',            'Helios Fallen',                'LILITH', 'community_estimate');
CALL bl2.upsert_location('SandwormLair_P',      'Writhing Deep (Lair)',         'LILITH', 'community_estimate');
CALL bl2.upsert_location('GaiusSanctuary_P',    'Paradise Sanctum',             'LILITH', 'community_estimate');

-- ============================================================
-- HEADHUNTER PACKS (1-5)
-- ============================================================
CALL bl2.upsert_location('Pumpkin_Patch_P',     'Hallowed Hollow',              'HEADHUNTER', 'community_estimate');
CALL bl2.upsert_location('Hunger_P',            'Gluttony Gulch',               'HEADHUNTER', 'community_estimate');
CALL bl2.upsert_location('Xmas_P',              'Marcus''s Mercenary Shop',     'HEADHUNTER', 'community_estimate');
CALL bl2.upsert_location('Distillery_P',        'Rotgut Distillery',            'HEADHUNTER', 'community_estimate');
CALL bl2.upsert_location('Easter_P',            'Wam Bam Island',               'HEADHUNTER', 'community_estimate');

