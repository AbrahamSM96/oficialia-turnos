-- ----------------------------------------------------------
-- MDB Tools - A library for reading MS Access database files
-- Copyright (C) 2000-2011 Brian Bruns and others.
-- Files in libmdb are licensed under LGPL and the utilities under
-- the GPL, see COPYING.LIB and COPYING files respectively.
-- Check out http://mdbtools.sourceforge.net
-- ----------------------------------------------------------

SET client_encoding = 'UTF-8';

CREATE TABLE IF NOT EXISTS "destinatario"
 (
	"id"			SERIAL, 
	"destinatario"			VARCHAR (255)
);

-- CREATE INDEXES ...
ALTER TABLE "destinatario" ADD CONSTRAINT "destinatario_pkey" PRIMARY KEY ("id");

CREATE TABLE IF NOT EXISTS "mun"
 (
	"id"			SERIAL, 
	"municipio"			VARCHAR (255)
);

-- CREATE INDEXES ...
ALTER TABLE "mun" ADD CONSTRAINT "mun_pkey" PRIMARY KEY ("id");

CREATE TABLE IF NOT EXISTS "principal"
 (
	"id"			INTEGER, 
	"folio"			VARCHAR (255), 
	"fecha"			DATE, 
	"día"			VARCHAR (255), 
	"paterno"			VARCHAR (255), 
	"materno"			VARCHAR (255), 
	"nombre"			VARCHAR (255), 
	"cargo envía"			VARCHAR (255), 
	"ua envía"			VARCHAR (255), 
	"area envía"			VARCHAR (255), 
	"num documento"			VARCHAR (255), 
	"fecha documento"			DATE, 
	"fecha recibido"			DATE, 
	"fecha turnado"			TIMESTAMP WITHOUT TIME ZONE, 
	"tipo asunto"			VARCHAR (255), 
	"prioridad"			VARCHAR (255), 
	"fecha lim"			DATE, 
	"resumen asunto"			TEXT, 
	"remitido a"			VARCHAR (255), 
	"cargo remitido"			VARCHAR (255), 
	"ua remitido"			VARCHAR (255), 
	"area remitido"			VARCHAR (255), 
	"instrucción"			VARCHAR (255), 
	"informacion complementaria"			TEXT, 
	"turno"			DOUBLE PRECISION, 
	"quíen recibe"			VARCHAR (255), 
	"fecha de entrega"			DATE, 
	"entregó respuesta"			VARCHAR (255), 
	"localidad"			VARCHAR (255), 
	"municipio"			VARCHAR (255), 
	"región"			VARCHAR (255), 
	"sector"			VARCHAR (255), 
	"área"			VARCHAR (255), 
	"especificar"			VARCHAR (255), 
	"hipervinculo"			TEXT, 
	"datos adjuntos"			Unknown_0012, 
	"petición"			VARCHAR (255), 
	"vía recepción"			VARCHAR (255), 
	"destinatario"			VARCHAR (255), 
	"tipo de recepción"			VARCHAR (255), 
	"link a volante"			TEXT, 
	"teléfono"			VARCHAR (255), 
	"anexos"			VARCHAR (255), 
	"recibe"			VARCHAR (255)
);

-- CREATE INDEXES ...

CREATE TABLE IF NOT EXISTS "priori"
 (
	"id"			SERIAL, 
	"prioridad"			VARCHAR (255)
);

-- CREATE INDEXES ...
ALTER TABLE "priori" ADD CONSTRAINT "priori_pkey" PRIMARY KEY ("id");

CREATE TABLE IF NOT EXISTS "programas"
 (
	"id"			SERIAL, 
	"programas"			VARCHAR (255)
);

-- CREATE INDEXES ...
ALTER TABLE "programas" ADD CONSTRAINT "programas_pkey" PRIMARY KEY ("id");

CREATE TABLE IF NOT EXISTS "region"
 (
	"id"			SERIAL, 
	"regiones"			VARCHAR (255)
);

-- CREATE INDEXES ...
ALTER TABLE "region" ADD CONSTRAINT "region_pkey" PRIMARY KEY ("id");

CREATE TABLE IF NOT EXISTS "sector"
 (
	"id"			SERIAL, 
	"sectores"			VARCHAR (255)
);

-- CREATE INDEXES ...
ALTER TABLE "sector" ADD CONSTRAINT "sector_pkey" PRIMARY KEY ("id");

CREATE TABLE IF NOT EXISTS "tipo_sol"
 (
	"id"			SERIAL, 
	"campo1"			VARCHAR (255)
);

-- CREATE INDEXES ...
ALTER TABLE "tipo_sol" ADD CONSTRAINT "tipo_sol_pkey" PRIMARY KEY ("id");


-- CREATE Relationships ...
