# MEGA2 — Catálogo experimental ampliado e origens puras N5–N6

Baseline: PureOrigins HF1, 1698 testes, 209 caminhos. O cap normativo não muda: Marciais ordinários N1–N4; demônios/deusas puros Sobrenaturais N1–N6. A declaração individual da Inata narrativa continua obrigatória, sem manifestação ou executor. Nenhuma concessão de Relíquia, Avatar, Eco ou progressão fictícia.

## Oito definições adicionais

Fonte C: `Continuar RPG Frederick Conquista(3).txt`, SHA256 `c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a`. Custo 1, nível mínimo 1, revisão `g09-starter-4`. Delegação autoral de 22/12/2026. As 16 revisões existentes não são alteradas.

| ID | Linha | Requisito | Efeito |
|---|---:|---|---|
| DF03 | 47899 | DF01 | +3 Reflexos contra ataques em área |
| DF16 | 47912 | — | +3 testes contra condições físicas |
| MB16 | 47968 | — | +3 testes contra quedas e deslocamentos involuntários |
| CJ16 | 48069 | CJ15 | +3 Investigação para interpretar símbolos e registros ritualísticos |
| MT06 | 48103 | — | +2 testes contra condições mentais |
| MT07 | 48104 | MT06 | +3 adicionais contra medo e intimidação sobrenatural |
| MT08 | 48105 | MT06 | +3 testes contra tentativas de manipulação mental |
| MT09 | 48106 | MT08 | +3 novos testes permitidos para encerrar condição mental |

São calculadores de testes contextuais sob arbitragem explícita do mestre, tal como os oito contextuais anteriores. Não integram automaticamente todos os fluxos de combate e não criam testes ou resistência a fenômenos absolutos. MT07 e MT09 somam o bônus geral de MT06 no respectivo contexto (total 5 quando ambos autorizados e adquiridos); a aplicação automática de MT06 a uma tentativa de manipulação que não seja condição mental não é presumida. O mestre arbitra a sobreposição de outros contextos, sem contar duas vezes o mesmo talento. Revisões e revogações preservadas, instalação explícita; não alterar campanha durante a instalação do patch.

## Sorteio

Mantém enumeração e RNG anteriores para até 16 opções elegíveis. Para 17–24 opções utiliza componentes conexos do grafo transitivo de pré-requisitos, enumera subconjuntos fechados de cada componente (limite 12 nós), computa completude por orçamento via convolução de sufixos e sorteia um índice uniforme com rejeição de viés de módulo. Cada combinação legal tem um único índice. O catálogo revisado é de custos unitários e sem conflitos cruzados adicionais. O alocador geral revalida o resultado. Não é otimizador de utilidade, nem método geral para qualquer catálogo arbitrário. Se não houver pacote completo, bloqueia. A seed da confirmação inclui a nova versão do catálogo quando instalada; não promete reproduzir a mesma ficha integral após mudança de catálogo, e fichas já criadas ficam intactas. N4/N5 ganham diversidade; N6 com exatamente 24 nós disponíveis ainda precisa de todos.

QA: dois fatos unitários, dois PostgreSQL e dois Chromium adicionais. Testes anteriores N4 continuam verificando orçamento, diversidade e pré-requisitos, não exigem mais os 16 nós fixos; N6 verifica presença do conjunto integral. Instalação e confirmação em campanha descartável apenas. Ainda requer validação local do .NET, formatador, build web e Chromium. Não encerra MEGA2: faltam Relíquias, demais origens e capacidades, conteúdo restante e composição racial mista.
