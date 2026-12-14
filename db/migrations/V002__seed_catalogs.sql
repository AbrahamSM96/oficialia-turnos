-- =============================================================================
-- V002__seed_catalogs.sql — initial catalog values (public, non-personal data).
--
-- Values come from the legacy Access lookup tables. Ids are kept EQUAL to the
-- legacy ids on purpose: Access stored them as text in Principal (e.g. Sector = "5"),
-- so the migrator can map them directly. Fixes applied (see docs/legacy-analysis.md):
--   * trailing spaces removed
--   * typos: "JÚAREZ" -> "JUÁREZ", "QUEJA CUIDADANA" -> "QUEJA CIUDADANA",
--     "SANTIANGO TULANTEPEC" -> "SANTIAGO TULANTEPEC DE LUGO GUERRERO"
--   * SECTOR id 14 "." is a placeholder, not a sector: not seeded (migrator maps it to NULL)
--   * TIPO_SOL has gaps in its ids (3, 8, 10...): kept as-is
--
-- reception_channel, reception_type and request_kind start empty (lost in Access;
-- admins fill them from the catalog screen).
-- =============================================================================

BEGIN;

-- Order matters for regions and priorities, so sort_order is set explicitly.
INSERT INTO region (id, name, sort_order) VALUES
    (1, 'REGIÓN I ACTOPAN', 1),
    (2, 'REGIÓN II HUEJUTLA DE REYES', 2),
    (3, 'REGIÓN III IXMIQUILPAN', 3),
    (4, 'REGIÓN IV PACHUCA', 4),
    (5, 'REGIÓN V TEPEAPULCO', 5),
    (6, 'REGIÓN VI TULA DE ALLENDE', 6),
    (7, 'REGIÓN VII TULANCINGO', 7),
    (8, 'REGIÓN VIII ZACUALTIPÁN', 8),
    (9, 'REGIÓN IX ZIMAPÁN', 9);

INSERT INTO priority (id, name, sort_order) VALUES
    (1, 'Normal', 1),
    (2, 'Alta', 2),
    (3, 'Muy alta', 3);

-- The rest are shown alphabetically (sort_order 0 = order by name).
INSERT INTO municipality (id, name) VALUES
    (1, 'ACATLAN'), (2, 'ACAXOCHITLAN'), (3, 'ACTOPAN'), (4, 'AGUA BLANCA DE ITURBIDE'),
    (5, 'AJACUBA'), (6, 'ALFAJAYUCAN'), (7, 'ALMOLOYA'), (8, 'APAN'),
    (9, 'ATITALAQUIA'), (10, 'ATLAPEXCO'), (11, 'ATOTONILCO EL GRANDE'), (12, 'ATOTONILCO DE TULA'),
    (13, 'CALNALI'), (14, 'CARDONAL'), (15, 'CUAUTEPEC DE HINOJOSA'), (16, 'CHAPANTONGO'),
    (17, 'CHAPULHUACAN'), (18, 'CHILCUAUTLA'), (19, 'EL ARENAL'), (20, 'ELOXOCHITLAN'),
    (21, 'EMILIANO ZAPATA'), (22, 'EPAZOYUCAN'), (23, 'FRANCISCO I. MADERO'), (24, 'HUASCA DE OCAMPO'),
    (25, 'HUAUTLA'), (26, 'HUAZALINGO'), (27, 'HUEHUETLA'), (28, 'HUEJUTLA DE REYES'),
    (29, 'HUICHAPAN'), (30, 'IXMIQUILPAN'), (31, 'JACALA DE LEDEZMA'), (32, 'JALTOCAN'),
    (33, 'JUAREZ HIDALGO'), (34, 'LA MISION'), (35, 'LOLOTLA'), (36, 'METEPEC'),
    (37, 'METZTITLAN'), (38, 'MINERAL DEL CHICO'), (39, 'MINERAL DEL MONTE'), (40, 'MINERAL DE LA REFORMA'),
    (41, 'MIXQUIAHUALA DE JUAREZ'), (42, 'MOLANGO DE ESCAMILLA'), (43, 'NICOLAS FLORES'), (44, 'NOPALA DE VILLAGRAN'),
    (45, 'OMITLAN DE JUAREZ'), (46, 'PACULA'), (47, 'PACHUCA DE SOTO'), (48, 'PISAFLORES'),
    (49, 'PROGRESO DE OBREGON'), (50, 'SAN AGUSTIN METZQUITITLAN'), (51, 'SAN AGUSTIN TLAXIACA'), (52, 'SAN BARTOLO TUTOTEPEC'),
    (53, 'SAN FELIPE ORIZATLAN'), (54, 'SAN SALVADOR'), (55, 'SANTIAGO DE ANAYA'), (56, 'SANTIAGO TULANTEPEC DE LUGO GUERRERO'),
    (57, 'SINGUILUCAN'), (58, 'TASQUILLO'), (59, 'TECOZAUTLA'), (60, 'TENANGO DE DORIA'),
    (61, 'TEPEAPULCO'), (62, 'TEPEHUACAN DE GUERRERO'), (63, 'TEPEJI DEL RIO DE OCAMPO'), (64, 'TEPETITLAN'),
    (65, 'TETEPANGO'), (66, 'TEZONTEPEC DE ALDAMA'), (67, 'TIANGUISTENGO'), (68, 'TIZAYUCA'),
    (69, 'TLAHUELILPAN'), (70, 'TLAHUILTEPA'), (71, 'TLANALAPA'), (72, 'TLANCHINOL'),
    (73, 'TLAXCOAPAN'), (74, 'TOLCAYUCA'), (75, 'TULA DE ALLENDE'), (76, 'TULANCINGO DE BRAVO'),
    (77, 'VILLA DE TEZONTEPEC'), (78, 'XOCHIATIPAN'), (79, 'XOCHICOATLAN'), (80, 'YAHUALICA'),
    (81, 'ZACUALTIPAN DE ANGELES'), (82, 'ZAPOTLAN DE JUAREZ'), (83, 'ZEMPOALA'), (84, 'ZIMAPAN');

INSERT INTO sector (id, name) VALUES
    (1, 'SALUD'),
    (2, 'SEP'),
    (3, 'VIVIENDA'),
    (4, 'SEGURIDAD'),
    (5, 'PROGRAMAS SOCIALES'),
    (6, 'CONAGUA'),
    (7, 'SCT'),
    (8, 'CFE'),
    (9, 'SEDATU'),
    (10, 'CULTURA'),
    (11, 'COORDINACIÓN DE BECAS BENITO JUÁREZ'),
    (12, 'SEGALMEX'),
    (13, 'SADER'),
    -- 14 "." intentionally skipped (placeholder)
    (15, 'SECRETARÍA DEL TRABAJO Y PREVISIÓN SOCIAL'),
    (16, 'OBRA PÚBLICA'),
    (17, 'CENTROS INTEGRADORES DE DESARROLLO'),
    (18, 'PETICIONES CIUDADANAS'),
    (19, 'OTRO'),
    (20, 'BANCOS BIENESTAR'),
    (21, 'INVITACIONES'),
    (22, 'JUICIOS DE AMPARO'),
    (23, 'EMERGENCIA SOCIAL Y NATURAL'),
    (24, 'AYUDA FUNCIONAL'),
    (25, 'QUEJA CIUDADANA');

INSERT INTO request_type (id, name) VALUES
    (1, 'VACUNACIÓN'),
    (2, 'ADULTOS MAYORES'),
    (4, 'APOYO A NIÑOS Y NIÑAS HIJOS DE MADRES TRABAJADORAS'),
    (5, 'BECA EDUCACIÓN BÁSICA BIENESTAR PARA LAS FAMILIAS'),
    (6, 'BECA EDUCACIÓN MEDIA SUPERIOR BENITO JUÁREZ'),
    (7, 'BECA EDUCACIÓN SUPERIOR JÓVENES ESCRIBIENDO EL FUTURO'),
    (9, 'CENTRO DE SALUD'),
    (11, 'CONFLICTOS AGRARIOS'),
    (12, 'DICONSA'),
    (13, 'DISCAPACIDAD'),
    (15, 'FAIS'),
    (19, 'HOSPITALES'),
    (20, 'IMSS'),
    (21, 'INFONAVIT'),
    (22, 'INPI'),
    (23, 'ISSSTE'),
    (24, 'JÓVENES CONSTRUYENDO EL FUTURO'),
    (25, 'LA ESCUELA ES NUESTRA'),
    (26, 'LICONSA'),
    (27, 'MEDICAMENTO'),
    (29, 'OBRA PÚBLICA'),
    (30, 'PLANTAS TRATADORAS'),
    (31, 'POZOS'),
    (32, 'QUEJAS'),
    (34, 'SEDENA'),
    (35, 'SEMBRANDO VIDA'),
    (36, 'SOLICITUD DE EMPLEO'),
    (37, 'SVJF'),
    (38, 'TRAMOS CARRETEROS'),
    (40, 'OTRO');

INSERT INTO program (id, name) VALUES
    (1, 'Línea de Bienestar'),
    (2, 'Tandas del Bienestar'),
    (3, 'Créditos a la palabra'),
    (4, 'Pensión para el Bienestar de las Personas con Discapacidad Permanente'),
    (5, 'Pensión para el Bienestar de las Personas Adultas Mayores'),
    (6, 'Niñas y Niños Hijos de Madres Trabajadoras'),
    (7, 'Sembrando Vida'),
    (8, 'Pensión Mujeres 63'),
    (9, 'Becas Rita Cetina');

INSERT INTO recipient (id, name) VALUES
    (1, 'DELEGADO DE PROGRAMAS PARA EL DESARROLLO EN EL ESTADO DE HIDALGO'),
    (2, 'PRESIDENTE CONSTITUCIONAL DE LOS ESTADOS UNIDOS MEXICANOS');

INSERT INTO role (id, code, name) VALUES
    (1, 'admin', 'Administrador'),
    (2, 'capturista', 'Capturista');

-- Because we inserted explicit ids, move each identity counter past the highest id,
-- otherwise the next row an admin adds would try to reuse id 1 and fail.
SELECT setval(pg_get_serial_sequence('region', 'id'),       (SELECT max(id) FROM region));
SELECT setval(pg_get_serial_sequence('priority', 'id'),     (SELECT max(id) FROM priority));
SELECT setval(pg_get_serial_sequence('municipality', 'id'), (SELECT max(id) FROM municipality));
SELECT setval(pg_get_serial_sequence('sector', 'id'),       (SELECT max(id) FROM sector));
SELECT setval(pg_get_serial_sequence('request_type', 'id'), (SELECT max(id) FROM request_type));
SELECT setval(pg_get_serial_sequence('program', 'id'),      (SELECT max(id) FROM program));
SELECT setval(pg_get_serial_sequence('recipient', 'id'),    (SELECT max(id) FROM recipient));
SELECT setval(pg_get_serial_sequence('role', 'id'),         (SELECT max(id) FROM role));

COMMIT;
