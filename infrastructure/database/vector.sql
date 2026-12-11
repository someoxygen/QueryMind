CREATE EXTENSION IF NOT EXISTS vector;
CREATE TABLE IF NOT EXISTS knowledge_embeddings (
 workspace_id uuid NOT NULL REFERENCES "Workspaces"("Id") ON DELETE CASCADE,
 asset_id uuid NOT NULL REFERENCES "Assets"("Id") ON DELETE CASCADE,
 model text NOT NULL,
 embedding vector(768) NOT NULL,
 PRIMARY KEY(workspace_id, model, asset_id)
);
CREATE INDEX IF NOT EXISTS knowledge_text_idx ON "Assets" USING gin(to_tsvector('simple',"Title" || ' ' || "Body")) WHERE "Kind"='knowledge';
