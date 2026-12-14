-- DLC locations for Borderlands 2 Item Pool Helper
-- Campaigns: SCARLETT, TORGUE, HAMMERLOCK, TINA, LILITH

-- ============================================================
-- SCARLETT (Captain Scarlett and Her Pirate's Booty)
-- ============================================================
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Orchid_OasisTown_P', 'Oasis', (SELECT campaign_id FROM campaign WHERE code = 'SCARLETT'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Orchid_Refinery_P', 'Washburne Refinery', (SELECT campaign_id FROM campaign WHERE code = 'SCARLETT'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Orchid_WormBelly_P', 'The Leviathan''s Lair', (SELECT campaign_id FROM campaign WHERE code = 'SCARLETT'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;

-- ============================================================
-- TORGUE (Mr. Torgue's Campaign of Carnage)
-- ============================================================
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Iris_Hub_P', 'Badass Crater of Badassitude', (SELECT campaign_id FROM campaign WHERE code = 'TORGUE'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Iris_Moxxi_P', 'Badass Crater Bar', (SELECT campaign_id FROM campaign WHERE code = 'TORGUE'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Iris_Arena_P', 'The Forge', (SELECT campaign_id FROM campaign WHERE code = 'TORGUE'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;

-- ============================================================
-- HAMMERLOCK (Sir Hammerlock's Big Game Hunt)
-- ============================================================
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Sage_PowerStation_P', 'Ardorton Station', (SELECT campaign_id FROM campaign WHERE code = 'HAMMERLOCK'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Sage_RockForest_P', 'Candlerakk''s Crag', (SELECT campaign_id FROM campaign WHERE code = 'HAMMERLOCK'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Sage_HyperionShip_P', 'H.S.S. Terminus', (SELECT campaign_id FROM campaign WHERE code = 'HAMMERLOCK'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;

-- ============================================================
-- TINA (Tiny Tina's Assault on Dragon Keep)
-- ============================================================
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Dead_Forest_P', 'The Forest', (SELECT campaign_id FROM campaign WHERE code = 'TINA'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Dungeon_P', 'Lair of Infinite Agony', (SELECT campaign_id FROM campaign WHERE code = 'TINA'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('CastleKeep_P', 'Dragon Keep', (SELECT campaign_id FROM campaign WHERE code = 'TINA'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('DungeonRaid_P', 'Winged Storm', (SELECT campaign_id FROM campaign WHERE code = 'TINA'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Village_P', 'Murderlin''s Temple', (SELECT campaign_id FROM campaign WHERE code = 'TINA'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;

-- ============================================================
-- LILITH (Commander Lilith & the Fight for Sanctuary)
-- ============================================================
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('Sandworm_P', 'The Burrows', (SELECT campaign_id FROM campaign WHERE code = 'LILITH'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('OldDust_P', 'Dahl Abandon', (SELECT campaign_id FROM campaign WHERE code = 'LILITH'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('ResearchCenter_P', 'Mt. Scarab Research Center', (SELECT campaign_id FROM campaign WHERE code = 'LILITH'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;
INSERT INTO location (map_code, display_name, campaign_id, map_code_verification) VALUES ('SanctuaryHole_DLC_P', 'Writhing Deep', (SELECT campaign_id FROM campaign WHERE code = 'LILITH'), 'unverified') ON CONFLICT(map_code) DO UPDATE SET display_name = excluded.display_name, campaign_id = excluded.campaign_id, map_code_verification = excluded.map_code_verification;

