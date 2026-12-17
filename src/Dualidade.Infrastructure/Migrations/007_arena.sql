-- Estado opcional; mapas e dimensões não são presumidos para campanhas existentes.
UPDATE app_campaigns SET state=jsonb_set(state,'{Arena}','null'::jsonb)
WHERE NOT (state ? 'Arena');
