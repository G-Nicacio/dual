-- Upgrade estrutural; nenhuma ficha mecânica ou recurso é criado por leitura/migração.
UPDATE app_campaigns SET state=jsonb_set(state,'{TalentCatalog}','[]'::jsonb)
WHERE NOT (state ? 'TalentCatalog');
UPDATE app_campaigns SET state=jsonb_set(state,'{MasteryRankCosts}','null'::jsonb)
WHERE NOT (state ? 'MasteryRankCosts');
