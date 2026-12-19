# Formato dos catálogos da fase 04

## Extensões L08-QA FINAL

Liberação mantém instância genérica e origem Relic; Imposição mantém o valor serializado Expansion e origem da técnica própria. Controlador só executa diretamente o recorte self conhecido sem efeitos/manutenção e com custos conhecidos; o servidor resolve contexto e revalida todas as referências. Prévia de Imposição não sorteia ou expõe tentativa futura.

`Relic.releaseConstraint` opcional, restrito ao mestre, possui `groupId` e `source`; mesma identidade de grupo impede Liberações simultâneas. Não associar nomes, nem inventar IDs canônicos. Uma raiz de Liberação agendada pode fixar `maintenanceGroup` interno de políticas Relic próprias na mesma cadência explícita. O cliente não registra esse grupo como efeito temporal genérico; ele deriva das políticas verificadas da revisão. Pagamento simultâneo, integral e fixado; campos nulos omitidos mantêm compatibilidade JSON. Cadências independentes e raízes temporizadas com efeitos estruturados continuam sem adaptador. [Contrato e limites L08](l08-qa-relatorio.md).

Importação exclusiva do mestre, com prévia e confirmação. Estes exemplos são **fixtures sintéticas de engenharia, sem valor canônico**; não são carregados automaticamente. Referência exata dos campos/enums: `src/Dualidade.Domain/Assets.cs`. Campos desconhecidos e scripts são recusados; toda revisão tem ID, versão e fonte. Visibilidade: 0 mestre, 1 controlador autorizado, 2 campanha. Não inclua segredo no texto de uma definição compartilhada.

Um lote mínimo para exercitar uma arma e propriedades:

```json
{
  "items": [{
    "id": "fixture-weapon", "version": "teste-1", "name": "Arma sintética",
    "kind": 0, "source": "Fixture de engenharia, não cânone", "verified": true,
    "visibility": 1, "weightKg": null, "price": null, "rarity": 0,
    "weapon": { "family": "long-blades", "dice": [{ "count": 1, "sides": 6 }],
      "allowedAttributes": [0], "reachMetres": 2, "hands": 1,
      "requirements": "Fixture", "effects": "Sem efeito automático" }
  }],
  "manifestations": [],
  "properties": [{
    "key": "strength", "version": "teste-1", "name": "FOR",
    "type": 0, "unit": "pontos", "appliesTo": [0], "onErase": 0,
    "source": "Fixture de referência de campo", "visibility": 1
  }, {
    "key": "dimensionality", "version": "teste-1", "name": "Dimensionalidade",
    "type": 0, "unit": "dimensões", "appliesTo": [5], "onErase": 1,
    "minimum": 1, "defaultValue": { "number": 3 },
    "source": "Contrato de teste P003", "visibility": 0
  }]
}
```

Criar duas cópias da arma no painel não duplica seu modelo. Desgastar uma até zero mantém a outra. Integridade omitida usa a tabela de raridade 100/200/400/800/1600; valor específico pode ser informado na revisão. Raridade de arma adiciona +0..4 ao acerto sem alterar dados. Tipos de item: 0 arma, 1 escudo, 2 armadura, 3 consumível, 4 munição, 5 ferramenta, 6 acessório. Peso/preço `null` significam desconhecidos, nunca zero inventado.

Quantidade de equipamento é sempre1 por cópia. Apenas tipos3/4 (consumível/munição) empilham. Pilha antiga de equipamento exige separação explícita pelo mestre; não importe quantidade2 como duas armas com integridade compartilhada. A integridade escrita vigente governa ações/carga até a restauração; o estado de destruição não pode ser desfeito por nova escrita. Ver [ADR0006](decisions/0006-inventory-integrity-fix.md).

Para FOR, registre entidade Personagem e fonte “FOR existente”, sem valor independente. Para dimensionalidade, registre primeiro uma entidade Cenário e use fonte independente com `{"number":4}`. Apagar produz 3, escrever `{"number":2}` é válido. Tipos: 0 número, 1 texto, 2 booleano; valores têm exatamente um dos campos `number`, `text`, `boolean`. Domínios e aplicabilidade são validados. `onErase`: 0 indisponível, 1 correção padrão, 2 consequência manual. Não registre ID, permissão, dono ou estado “vivo” como propriedade manipulável.

Manifestação manual mínima, para importar em outro lote:

```json
{
  "manifestations": [{
    "id": "fixture-manual", "version": "teste-1", "name": "Manifestação sintética",
    "publicDescription": "Exercício manual de engenharia",
    "mechanics": "Uma consequência explicitamente arbitrada",
    "category": 8, "origin": { "entityKind": 0 },
    "access": { "requirements": [], "eligible": true, "known": true },
    "activation": { "kind": 0, "actionCost": "manual" },
    "targeting": { "resolution": 0 },
    "duration": { "unit": "manual", "survivesAccessLoss": false },
    "effects": [{ "order": 0, "operation": 0, "onResult": "manual",
      "description": "Consequência narrativa confirmada pelo mestre" }],
    "source": "Fixture sintética, não poder canônico",
    "verified": true, "manualOnly": true, "visibility": 1
  }]
}
```

Categorias: 0 Vox, 1 Vox0, 2 racial, 3 Arte Demoníaca, 4 inata, 5 Relíquia, 6 Imposição, 7 Liberação, 8 especial. A categoria 6 conserva o discriminador numérico e o símbolo legado C# `ManifestationCategory.Expansion` para compatibilidade; não é uma segunda categoria. Inata/Imposição referenciam `origin.techniqueId` existente; Relíquia/Liberação referenciam `origin.relicId` existente, vínculo e consentimento. Maestria, requisitos, conhecimento e elegibilidade são dados distintos; o mestre arbitra o que ainda não tem execução automática.

Efeitos: 0 manual, 1 dano, 2 cura, 3 energia, 4 condição, 5 anatomia, 6 propriedade, 7 movimento, 8 entidade, 9 acesso, 10 integridade. Dano/cura exigem `amount>0`; energia aceita ajuste explícito limitado à reserva; integridade positiva desgasta, negativa repara cópia não destruída. Propriedade usa `referenceId`, `propertyAction` (0 apagar, 1 escrever, 2 ambos) e `propertyValue` tipado. Cura escolhe parcelas e usa o método/restrições da revisão. Condição de combate/movimento/entidade/acesso permanecem reconhecimento manual, sem fingir que foram executados.

`onResult` aceita `always`, `manual`, `success`, `failure`, `critical`. O resultado é declarado pelo mestre no registro manual; só suas etapas aplicáveis são confirmadas, em ordem. Crítico também habilita etapas de sucesso, sem multiplicador de dano implícito. Nenhuma rolagem ou resolução de defesa foi antecipada. Custos pagos vêm de `energyPolicyIds` registradas na ficha, nunca de um total enviado pelo cliente; `maintenancePolicyIds` e unidades de turno/evento são contratos para integração posterior.

Para herdar, use `inheritsId`, `inheritsVersion`, `explicitOverrides`. Grupos possíveis: `origin`, `access`, `activation`, `targeting`, `duration`, `effects`, `energyPolicyIds`, `maintenancePolicyIds`, `maximumUses`, `cooldownSeconds`, `resourceCosts`, `presentation`. Grupo não marcado herda o pai. Ciclos e tornar pública uma definição herdada de pai reservado são recusados. Encerrar a janela de revisões e abrir outra é necessário para os próximos usos receberem a nova versão; instâncias antigas permanecem fixadas.
