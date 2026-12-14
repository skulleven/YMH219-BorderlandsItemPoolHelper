-- Seed campaigns for Borderlands 2 Item Pool Helper (SQLite 3).
-- Stored procedures from PostgreSQL are replaced by direct idempotent INSERT ... ON CONFLICT statements in seed files.

INSERT INTO campaign (campaign_id, code, display_name) VALUES
    (1, 'BASE',       'Borderlands 2'),
    (2, 'SCARLETT',   'Captain Scarlett and Her Pirate''s Booty'),
    (3, 'TORGUE',     'Mr. Torgue''s Campaign of Carnage'),
    (4, 'HAMMERLOCK', 'Sir Hammerlock''s Big Game Hunt'),
    (5, 'TINA',       'Tiny Tina''s Assault on Dragon Keep'),
    (6, 'LILITH',     'Commander Lilith & the Fight for Sanctuary'),
    (7, 'HEADHUNTER', 'Headhunter Packs')
ON CONFLICT (campaign_id) DO UPDATE SET
    code         = excluded.code,
    display_name = excluded.display_name;
