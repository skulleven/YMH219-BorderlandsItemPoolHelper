-- Scope hunt targets to a specific (item_id, enemy_id) drop source so selecting
-- an item that drops in multiple locations only hunts the selected source.

DROP TABLE IF EXISTS hunt_target;

CREATE TABLE hunt_target (
    item_id   INTEGER NOT NULL REFERENCES item(item_id) ON DELETE CASCADE,
    enemy_id  INTEGER NOT NULL REFERENCES enemy(enemy_id) ON DELETE CASCADE,
    is_active INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0, 1)),
    added_at  TEXT NOT NULL DEFAULT (datetime('now')),
    PRIMARY KEY (item_id, enemy_id)
);

