-- Metadados opcionais. Nenhum encontro ou personagem é iniciado automaticamente.
UPDATE app_campaigns SET state=jsonb_set(state,'{Encounters}','null'::jsonb)
WHERE NOT (state ? 'Encounters');
