#!/bin/sh
# Development database: meteo_vda_dev and its two roles. Run once by the
# postgres image, as superuser, when the data volume is empty. CI runs it too,
# on its service container.
#
#   meteo_vda_dev_migrator  owns the database, applies the migrations
#   meteo_vda_dev_app       reads and writes rows only
set -eu

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname postgres \
  -v app_password="$METEO_VDA_APP_PASSWORD" \
  -v migrator_password="$METEO_VDA_MIGRATOR_PASSWORD" <<'SQL'
CREATE ROLE meteo_vda_dev_migrator LOGIN PASSWORD :'migrator_password';
CREATE ROLE meteo_vda_dev_app LOGIN PASSWORD :'app_password';

CREATE DATABASE meteo_vda_dev OWNER meteo_vda_dev_migrator;
REVOKE ALL ON DATABASE meteo_vda_dev FROM PUBLIC;
GRANT CONNECT ON DATABASE meteo_vda_dev TO meteo_vda_dev_app;

\connect meteo_vda_dev

ALTER SCHEMA public OWNER TO meteo_vda_dev_migrator;
REVOKE ALL ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO meteo_vda_dev_app;

ALTER DEFAULT PRIVILEGES FOR ROLE meteo_vda_dev_migrator IN SCHEMA public
  GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO meteo_vda_dev_app;
ALTER DEFAULT PRIVILEGES FOR ROLE meteo_vda_dev_migrator IN SCHEMA public
  GRANT USAGE, SELECT ON SEQUENCES TO meteo_vda_dev_app;
SQL
