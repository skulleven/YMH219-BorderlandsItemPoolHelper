-- Seeding helpers. All fail fast (RAISE EXCEPTION) on unknown references; nothing is silently skipped.

CREATE OR REPLACE PROCEDURE bl2.upsert_location(
    p_map_code text, p_display_name text, p_campaign_code text,
    p_verification bl2.verification DEFAULT 'unverified')
LANGUAGE plpgsql AS $$
DECLARE v_campaign smallint;
BEGIN
    SELECT campaign_id INTO v_campaign FROM bl2.campaign WHERE code = p_campaign_code;
    IF v_campaign IS NULL THEN
        RAISE EXCEPTION 'Unknown campaign code: %', p_campaign_code;
    END IF;
    INSERT INTO bl2.location(map_code, display_name, campaign_id, map_code_verification)
    VALUES (p_map_code, p_display_name, v_campaign, p_verification)
    ON CONFLICT (map_code) DO UPDATE
        SET display_name = EXCLUDED.display_name,
            campaign_id  = EXCLUDED.campaign_id,
            map_code_verification = EXCLUDED.map_code_verification;
END $$;

CREATE OR REPLACE PROCEDURE bl2.upsert_item(
    p_name text, p_rarity bl2.rarity, p_type bl2.item_type,
    p_manufacturer text DEFAULT NULL, p_notes text DEFAULT NULL)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO bl2.item(name, rarity, item_type, manufacturer, notes)
    VALUES (p_name, p_rarity, p_type, p_manufacturer, p_notes)
    ON CONFLICT (name) DO UPDATE
        SET rarity = EXCLUDED.rarity, item_type = EXCLUDED.item_type,
            manufacturer = EXCLUDED.manufacturer, notes = EXCLUDED.notes;
END $$;

-- Adds/updates one item inside an enemy's pool. Creates the enemy and pool if needed.
CREATE OR REPLACE PROCEDURE bl2.upsert_drop(
    p_map_code text, p_enemy text, p_kind bl2.enemy_kind, p_item text,
    p_pool_chance numeric, p_weight numeric DEFAULT 1,
    p_verification bl2.verification DEFAULT 'unverified',
    p_source text DEFAULT NULL, p_pool_code text DEFAULT 'dedicated')
LANGUAGE plpgsql AS $$
DECLARE v_loc int; v_item int; v_enemy int; v_pool int;
BEGIN
    SELECT location_id INTO v_loc FROM bl2.location WHERE map_code = p_map_code;
    IF v_loc IS NULL THEN RAISE EXCEPTION 'Unknown map_code: %', p_map_code; END IF;

    SELECT item_id INTO v_item FROM bl2.item WHERE name = p_item;
    IF v_item IS NULL THEN RAISE EXCEPTION 'Unknown item: % (seed 010_items.sql first)', p_item; END IF;

    INSERT INTO bl2.enemy(name, kind, location_id) VALUES (p_enemy, p_kind, v_loc)
    ON CONFLICT (name, location_id) DO UPDATE SET kind = EXCLUDED.kind
    RETURNING enemy_id INTO v_enemy;

    INSERT INTO bl2.loot_pool(enemy_id, pool_code, drop_chance, verification, source)
    VALUES (v_enemy, p_pool_code, p_pool_chance, p_verification, p_source)
    ON CONFLICT (enemy_id, pool_code) DO UPDATE
        SET drop_chance = EXCLUDED.drop_chance, verification = EXCLUDED.verification,
            source = COALESCE(EXCLUDED.source, bl2.loot_pool.source)
    RETURNING loot_pool_id INTO v_pool;

    INSERT INTO bl2.loot_pool_item(loot_pool_id, item_id, weight) VALUES (v_pool, v_item, p_weight)
    ON CONFLICT (loot_pool_id, item_id) DO UPDATE SET weight = EXCLUDED.weight;
END $$;

INSERT INTO bl2.campaign(campaign_id, code, display_name) VALUES
    (1, 'BASE',    'Borderlands 2'),
    (2, 'SCARLETT','Captain Scarlett and Her Pirate''s Booty'),
    (3, 'TORGUE',  'Mr. Torgue''s Campaign of Carnage'),
    (4, 'HAMMERLOCK','Sir Hammerlock''s Big Game Hunt'),
    (5, 'TINA',    'Tiny Tina''s Assault on Dragon Keep'),
    (6, 'LILITH',  'Commander Lilith & the Fight for Sanctuary'),
    (7, 'HEADHUNTER','Headhunter Packs')
ON CONFLICT (campaign_id) DO NOTHING;

