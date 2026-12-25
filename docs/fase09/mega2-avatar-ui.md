# G09-MEGA2 — Interface autoral de Avatar N1–N6

Baseline AvatarConfirm: 1.991 testes homologados. A condição excepcional é uma seleção explícita e separada da origem/estágio. Humano e híbridos podem usar Avatar Marcial ou Sobrenatural, com momento e fonte por slot; o segundo exige uma Relíquia distinta, legítima e consentida por slot. A interface limita a geração a N6; teto racial sobrenatural 10 permanece. Não há Aspecto ou executor fabricado.

- `InitialAvatars` é enviado na receita de prévia, salvamento e regenerações locais. A receita não é um template portável, e exportações parciais não contêm as declarações.
- Rascunhos salvos têm edição estrutural e duplicação local bloqueadas. Cópia de revisão pelo servidor permanece sujeita ao gate existente de candidatos consumidos; não se transfere autoridade histórica a outra identidade de rascunho.
- Prepare exige reafirmação explícita de todos os slots ativos selecionados e não aceita seleção com `RelicFailures`. O ID aleatório real é criado antes do Prepare, validado na aquisição retornada e reutilizado no Confirm, inclusive em retry do mesmo selo. O servidor é a autoridade.
- Aprendizado inicial de Vox permanece indisponível neste adaptador. Nenhuma promoção de talentos experimentais; N7–N10 continuam pendentes de conteúdo e autoridade.
- QA: cinco casos Node (planos, seleção, isolamento, aquisição preparada e portabilidade), dois Chromium (Marcial N6 sem vínculo e lote híbrido divino no Desconhecimento N6 com A confirmado, B alterado, C confirmado). O lote verifica ID real, titularidade, ausência de ativos novos, natureza/estágio privados e aparência humana no campo de perfil. O teste PG existente de confirmação verifica origem, natureza/estágio e aparência explicitamente. Não publica NPCs privados.

Nenhuma alteração no backend de produção ou de cânone. C# e Chromium dependem da homologação DEV. Não amplia o timeout global.
