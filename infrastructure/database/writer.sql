-- Gives qm_writer full control of the commerce schema only. QueryMind connects as qm_writer solely to run SQL that a user
-- confirmed in the write-approval dialog; every other query runs as qm_reader in a read-only transaction.
-- Idempotent: run after demo.sql on every local start; skipped when the qm_writer role does not exist.
DO $$
DECLARE item record;
BEGIN
  IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'qm_writer') THEN RETURN; END IF;
  EXECUTE format('GRANT CONNECT ON DATABASE %I TO qm_writer', current_database());
  ALTER SCHEMA commerce OWNER TO qm_writer;
  FOR item IN
    SELECT c.relname, c.relkind FROM pg_class c
    WHERE c.relnamespace = 'commerce'::regnamespace AND c.relkind IN ('r', 'p', 'v', 'm', 'S', 'f') AND c.relowner <> 'qm_writer'::regrole
  LOOP
    EXECUTE format('ALTER %s commerce.%I OWNER TO qm_writer',
      CASE item.relkind WHEN 'v' THEN 'VIEW' WHEN 'm' THEN 'MATERIALIZED VIEW' WHEN 'S' THEN 'SEQUENCE' WHEN 'f' THEN 'FOREIGN TABLE' ELSE 'TABLE' END, item.relname);
  END LOOP;
  -- qm_reader can read everything in commerce, including tables users create later through approved SQL.
  GRANT USAGE ON SCHEMA commerce TO qm_reader;
  GRANT SELECT ON ALL TABLES IN SCHEMA commerce TO qm_reader;
  ALTER DEFAULT PRIVILEGES FOR ROLE qm_writer IN SCHEMA commerce GRANT SELECT ON TABLES TO qm_reader;
END $$;
