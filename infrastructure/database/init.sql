\set ON_ERROR_STOP on
\getenv reader_password QM_READER_PASSWORD
\getenv app_password QM_APP_PASSWORD
\getenv writer_password QM_WRITER_PASSWORD
CREATE ROLE qm_app LOGIN PASSWORD :'app_password';
CREATE DATABASE querymind_app OWNER qm_app;
\connect querymind_app
CREATE EXTENSION IF NOT EXISTS vector;
\connect postgres
CREATE DATABASE querymind_demo;
CREATE ROLE qm_reader LOGIN PASSWORD :'reader_password';
CREATE ROLE qm_writer LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT PASSWORD :'writer_password';
REVOKE ALL ON DATABASE querymind_app FROM PUBLIC;
\connect querymind_demo
\i /docker-entrypoint-initdb.d/commerce/demo.sql
\i /docker-entrypoint-initdb.d/commerce/writer.sql
