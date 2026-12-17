-- Catálogos e relações opcionais. Nenhum item, alma ou técnica canônica é criado.
UPDATE app_campaigns SET state=jsonb_set(state,'{Assets}','null'::jsonb)
WHERE NOT (state ? 'Assets');
