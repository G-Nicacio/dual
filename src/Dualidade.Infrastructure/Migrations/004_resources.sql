-- Metadados opcionais: nenhum saldo ou HP é preenchido por migração/leitura.
UPDATE app_campaigns SET state=jsonb_set(state,'{Timeline}','null'::jsonb)
WHERE NOT (state ? 'Timeline');
