-- Borderlands 2 Item Pool Helper :: core schema (SQLite 3)
-- Idempotent: safe to run repeatedly. Requires PRAGMA foreign_keys = ON.

CREATE TABLE IF NOT EXISTS campaign (
    campaign_id  INTEGER PRIMARY KEY,
    code         TEXT NOT NULL UNIQUE,
    display_name TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS location (
    location_id           INTEGER PRIMARY KEY AUTOINCREMENT,
    map_code              TEXT NOT NULL UNIQUE,
    display_name          TEXT NOT NULL UNIQUE,
    campaign_id           INTEGER NOT NULL REFERENCES campaign(campaign_id),
    map_code_verification TEXT NOT NULL DEFAULT 'unverified'
        CHECK (map_code_verification IN ('unverified', 'community_estimate', 'verified')),
    CHECK (length(map_code) > 0 AND map_code NOT GLOB '*[^A-Za-z0-9_]*')
);

CREATE TABLE IF NOT EXISTS item (
    item_id      INTEGER PRIMARY KEY AUTOINCREMENT,
    name         TEXT NOT NULL UNIQUE,
    rarity       TEXT NOT NULL
        CHECK (rarity IN ('common','uncommon','rare','epic','e_tech','unique','legendary','seraph','pearlescent','effervescent')),
    item_type    TEXT NOT NULL
        CHECK (item_type IN ('pistol','smg','shotgun','assault_rifle','sniper','launcher','shield','grenade','relic','class_mod')),
    manufacturer TEXT NULL,
    notes        TEXT NULL
);

CREATE TABLE IF NOT EXISTS enemy (
    enemy_id    INTEGER PRIMARY KEY AUTOINCREMENT,
    name        TEXT NOT NULL,
    kind        TEXT NOT NULL
        CHECK (kind IN ('story_boss','mini_boss','named','raid_boss','rare_spawn')),
    location_id INTEGER NOT NULL REFERENCES location(location_id) ON DELETE CASCADE,
    UNIQUE (name, location_id)
);

-- One roll per kill: with probability drop_chance the pool drops ONE item, chosen by weight.
CREATE TABLE IF NOT EXISTS loot_pool (
    loot_pool_id INTEGER PRIMARY KEY AUTOINCREMENT,
    enemy_id     INTEGER NOT NULL REFERENCES enemy(enemy_id) ON DELETE CASCADE,
    pool_code    TEXT NOT NULL DEFAULT 'dedicated',
    drop_chance  REAL NOT NULL CHECK (drop_chance > 0 AND drop_chance <= 1),
    verification TEXT NOT NULL DEFAULT 'unverified'
        CHECK (verification IN ('unverified', 'community_estimate', 'verified')),
    source       TEXT NULL,
    UNIQUE (enemy_id, pool_code)
);

CREATE TABLE IF NOT EXISTS loot_pool_item (
    loot_pool_id INTEGER NOT NULL REFERENCES loot_pool(loot_pool_id) ON DELETE CASCADE,
    item_id      INTEGER NOT NULL REFERENCES item(item_id) ON DELETE RESTRICT,
    weight       REAL NOT NULL DEFAULT 1 CHECK (weight > 0),
    PRIMARY KEY (loot_pool_id, item_id)
);

-- User's personal hunt list (what the overlay highlights).
CREATE TABLE IF NOT EXISTS hunt_target (
    item_id   INTEGER PRIMARY KEY REFERENCES item(item_id) ON DELETE CASCADE,
    is_active INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0, 1)),
    added_at  TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS schema_migration (
    script_name TEXT PRIMARY KEY,
    checksum    TEXT NOT NULL,
    applied_at  TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE INDEX IF NOT EXISTS ix_enemy_location ON enemy(location_id);
CREATE INDEX IF NOT EXISTS ix_pool_item_item ON loot_pool_item(item_id);

-- Effective per-kill chance of each item = pool chance * (item weight / total pool weight).
DROP VIEW IF EXISTS v_item_drop_chance;
CREATE VIEW v_item_drop_chance AS
SELECT  l.location_id,
        l.map_code,
        l.display_name AS location_name,
        c.code         AS campaign_code,
        e.enemy_id,
        e.name         AS enemy_name,
        e.kind         AS enemy_kind,
        i.item_id,
        i.name         AS item_name,
        i.rarity,
        CASE i.rarity
            WHEN 'common'       THEN 0
            WHEN 'uncommon'     THEN 1
            WHEN 'rare'         THEN 2
            WHEN 'epic'         THEN 3
            WHEN 'e_tech'       THEN 4
            WHEN 'unique'       THEN 5
            WHEN 'legendary'    THEN 6
            WHEN 'seraph'       THEN 7
            WHEN 'pearlescent'  THEN 8
            WHEN 'effervescent' THEN 9
        END AS rarity_rank,
        i.item_type,
        i.manufacturer,
        p.pool_code,
        p.drop_chance  AS pool_drop_chance,
        ROUND(p.drop_chance * pi.weight
            / SUM(pi.weight) OVER (PARTITION BY p.loot_pool_id), 6) AS item_drop_chance,
        p.verification,
        p.source
FROM loot_pool_item pi
JOIN loot_pool p ON p.loot_pool_id = pi.loot_pool_id
JOIN item      i ON i.item_id      = pi.item_id
JOIN enemy     e ON e.enemy_id     = p.enemy_id
JOIN location  l ON l.location_id  = e.location_id
JOIN campaign  c ON c.campaign_id  = l.campaign_id;
