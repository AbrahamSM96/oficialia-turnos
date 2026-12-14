-- =============================================================================
-- V003__search.sql — accent-insensitive search for the document list.
--
-- unaccent('Juárez') = 'Juarez', so searching "juarez" also finds "JUÁREZ".
-- It ships with PostgreSQL ("contrib", included in the Windows installer) and is a
-- trusted extension: the database owner can enable it without superuser rights.
-- With ~1,500 documents per year a plain scan is fast enough; no extra index needed.
-- =============================================================================

CREATE EXTENSION IF NOT EXISTS unaccent;
