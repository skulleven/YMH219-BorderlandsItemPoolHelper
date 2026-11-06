-- Borderlands 2 Item Pool Helper :: core schema (PostgreSQL 16+)
-- Idempotent: safe to run repeatedly.

CREATE SCHEMA IF NOT EXISTS bl2;

DO $$ BEGIN
    CREATE TYPE bl2.rarity AS ENUM
        ('common','uncommon','rare','epic','e_tech','unique','legendary','seraph','pearlescent','effervescent');
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

DO $$ BEGIN
    CREATE TYPE bl2.item_type AS ENUM
        ('pistol','smg','shotgun','assault_rifle','sniper','launcher','shield','grenade','relic','class_mod');
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

DO $$ BEGIN
    CREATE TYPE bl2.enemy_kind AS ENUM ('story_boss','mini_boss','named','raid_boss','rare_spawn');
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

-- unverified        : from memory / single unconfirmed source; must be reviewed.
-- community_estimate: matches community-cited figures (wiki / lootlemon / patch notes).
-- verified          : confirmed against game data (BLCMM / OpenBLCMM dump).
DO $$ BEGIN
    CREATE TYPE bl2.verification AS ENUM ('unverified','community_estimate','verified');
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

CREATE TABLE IF NOT EXISTS bl2.campaign (
    campaign_id  smallint PRIMARY KEY,
    code         text NOT NULL UNIQUE,
    display_name text NOT NULL
);

CREATE TABLE IF NOT EXISTS bl2.location (
    location_id  integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    map_code     text NOT NULL UNIQUE,          -- UE3 persistent package name, e.g. 'Glacial_P'
    display_name text NOT NULL UNIQUE,
    campaign_id  smallint NOT NULL REFERENCES bl2.campaign(campaign_id),
    map_code_verification bl2.verification NOT NULL DEFAULT 'unverified',
    CONSTRAINT ck_location_map_code CHECK (map_code ~ '^[A-Za-z0-9_]+$')
);

CREATE TABLE IF NOT EXISTS bl2.item (
    item_id      integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name         text NOT NULL UNIQUE,
    rarity       bl2.rarity NOT NULL,
    item_type    bl2.item_type NOT NULL,
    manufacturer text NULL,                     -- NULL when manufacturer varies (grenades, some shields)
    notes        text NULL
);

CREATE TABLE IF NOT EXISTS bl2.enemy (
    enemy_id     integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name         text NOT NULL,
    kind         bl2.enemy_kind NOT NULL,
    location_id  integer NOT NULL REFERENCES bl2.location(location_id) ON DELETE CASCADE,
    CONSTRAINT uq_enemy_name_location UNIQUE (name, location_id)
);

-- One roll per kill: with probability drop_chance the pool drops ONE item, chosen by weight.
CREATE TABLE IF NOT EXISTS bl2.loot_pool (
    loot_pool_id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    enemy_id     integer NOT NULL REFERENCES bl2.enemy(enemy_id) ON DELETE CASCADE,
    pool_code    text NOT NULL DEFAULT 'dedicated',
    drop_chance  numeric(7,6) NOT NULL,
    verification bl2.verification NOT NULL DEFAULT 'unverified',
    source       text NULL,
    CONSTRAINT uq_pool_enemy_code UNIQUE (enemy_id, pool_code),
    CONSTRAINT ck_pool_chance CHECK (drop_chance > 0 AND drop_chance <= 1)
);

CREATE TABLE IF NOT EXISTS bl2.loot_pool_item (
    loot_pool_id integer NOT NULL REFERENCES bl2.loot_pool(loot_pool_id) ON DELETE CASCADE,
    item_id      integer NOT NULL REFERENCES bl2.item(item_id) ON DELETE RESTRICT,
    weight       numeric(9,4) NOT NULL DEFAULT 1,
    PRIMARY KEY (loot_pool_id, item_id),
    CONSTRAINT ck_pool_item_weight CHECK (weight > 0)
);

-- User's personal hunt list (what the overlay highlights).
CREATE TABLE IF NOT EXISTS bl2.hunt_target (
    item_id   integer PRIMARY KEY REFERENCES bl2.item(item_id) ON DELETE CASCADE,
    is_active boolean NOT NULL DEFAULT true,
    added_at  timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE IF NOT EXISTS bl2.schema_migration (
    script_name text PRIMARY KEY,
    checksum    text NOT NULL,
    applied_at  timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS ix_enemy_location   ON bl2.enemy(location_id);
CREATE INDEX IF NOT EXISTS ix_pool_item_item   ON bl2.loot_pool_item(item_id);

-- Effective per-kill chance of each item = pool chance * (item weight / total pool weight).
CREATE OR REPLACE VIEW bl2.v_item_drop_chance AS
SELECT  l.location_id,
        l.map_code,
        l.display_name                         AS location_name,
        c.code                                 AS campaign_code,
        e.enemy_id,
        e.name                                 AS enemy_name,
        e.kind                                 AS enemy_kind,
        i.item_id,
        i.name                                 AS item_name,
        i.rarity,
        i.item_type,
        i.manufacturer,
        p.pool_code,
        p.drop_chance                          AS pool_drop_chance,
        (p.drop_chance * pi.weight
            / SUM(pi.weight) OVER (PARTITION BY p.loot_pool_id))::numeric(9,6) AS item_drop_chance,
        p.verification,
        p.source
FROM bl2.loot_pool_item pi
JOIN bl2.loot_pool p ON p.loot_pool_id = pi.loot_pool_id
JOIN bl2.item      i ON i.item_id      = pi.item_id
JOIN bl2.enemy     e ON e.enemy_id     = p.enemy_id
JOIN bl2.location  l ON l.location_id  = e.location_id
JOIN bl2.campaign  c ON c.campaign_id  = l.campaign_id;

