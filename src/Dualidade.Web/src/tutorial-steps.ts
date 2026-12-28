// `inside` é a aba interna onde o trecho mora.
// Um passo abre uma seção. Cada instrução pode apontar para um trecho da tela pelo texto que já está escrito nele.
export type Instruction = { text: string; spot?: string; inside?: string; needs?: string };
export type Step = { title: string; tab?: string; intro: string; items: Instruction[] };
const sheet = 'Abra uma ficha primeiro. Isto fica dentro dela.';
const missing = 'Este trecho ainda não está na tela.';

const master: Step[] = [
  { title: 'Como o site funciona', intro: 'O menu da esquerda abre cada parte da campanha.', items: [
    { text: 'Jogar é o que se usa durante a sessão. Consultar guarda itens, registros e regras da mesa. Conduzir só você vê.' },
    { text: 'Botões que começam com “Prévia” ou “Revisar” só mostram o que vai acontecer. Nada muda até você confirmar na janela seguinte.' },
    { text: 'Quase toda alteração pede um motivo. Ele fica no histórico, para você lembrar depois.' }] },
  { title: 'Prepare a campanha', tab: 'Administração', intro: 'Faça isto uma vez, antes da primeira sessão.', items: [
    { text: 'Importe os talentos e autorize todos de uma vez.', spot: 'Importar talentos verificados' },
    { text: 'Convide os jogadores pelo e-mail da conta deles. O link vale 48 horas e serve uma vez.', spot: 'Convites e participantes' },
    { text: 'Escreva registros e escolha quem conhece cada um.', spot: 'Conhecimento e registros' }] },
  { title: 'Traga itens e poderes', tab: 'Inventário e catálogos', intro: 'Equipamentos, Vox e Relíquias entram por aqui.', items: [
    { text: 'Cole o arquivo do catálogo e valide antes de importar.', inside: 'Catálogos', spot: 'Editor e importador tipado' },
    { text: 'Com um modelo aprovado, crie a cópia que vai para as mãos de alguém.', inside: 'Inventário', spot: 'Criar cópia de modelo aprovado' }] },
  { title: 'Crie as fichas', tab: 'Fichas', intro: 'Cada personagem tem a própria ficha, com notas públicas e notas só suas.', items: [
    { text: 'Crie a ficha e clique nela para abrir.', spot: 'Nova ficha independente' },
    { text: 'Dentro da ficha, inicialize no nível 1 e distribua os pontos.', spot: 'Ficha mecânica', needs: sheet },
    { text: 'Inicialize os recursos. Sem Energy registrada, a ficha não aparece na lista do combate.', spot: 'Energy e saúde', needs: sheet },
    { text: 'No fim da página, entregue o controle ao jogador.', spot: 'Permissões desta ficha', needs: sheet }] },
  { title: 'Gere NPCs', tab: 'Gerador de NPCs', intro: 'O gerador monta vários candidatos e você fica com os que quiser.', items: [
    { text: 'Escolha quantidade, origem e nível. O resto é opcional.', spot: 'Receita da prévia' },
    { text: 'Gere a prévia, marque os candidatos de que gostou e salve o rascunho.' },
    { text: 'Prepare as fichas integrais e confirme. Só então os NPCs entram na campanha, visíveis apenas para você.' }] },
  { title: 'Monte um combate', tab: 'Combate', intro: 'Você marca quem luta e o formulário puxa o que cada um tem em uso.', items: [
    { text: 'Marque os participantes. Confira posição, time e ataques de cada um e diga que as posições estão certas.', spot: 'Preparar encontro (mestre)' },
    { text: 'Revise o encontro, crie e depois revise a iniciativa.' },
    { text: 'No turno de cada um, escolha ataque e alvo, revise e confirme. Quem foi atacado escolhe a reação antes do resultado.' }] },
  { title: 'Coloque no mapa', tab: 'Arena', intro: 'A arena é opcional. Sem ela, o combate segue só pela ficha.', items: [
    { text: 'Com o encontro criado, desenhe o mapa: tamanho, paredes e terreno. Depois confira o tamanho de cada personagem e abra a arena.', spot: 'Preparar ou editar arena (mestre)' },
    { text: 'Clique no mapa para marcar o destino e revise o trajeto. Paredes, altura e terreno entram na conta.' }] },
  { title: 'Conduza a sessão', tab: 'Mesa', intro: 'Durante o jogo, fique aqui: recursos, mapa, combate e testes na mesma página.', items: [
    { text: 'Pause a mesa ou volte a um ponto seguro quando algo sair errado.', spot: 'Ferramentas da mesa' },
    { text: 'Role testes. O servidor soma perícia, talento e implante sozinho.', spot: 'Testes', needs: 'Os testes aparecem quando existe uma ficha inicializada.' }] },
  { title: 'Passe o tempo', tab: 'Tempo e descanso', intro: 'O relógio da campanha só anda quando você manda.', items: [
    { text: 'Avance o tempo da narrativa.' },
    { text: 'Planeje o descanso do grupo e veja quanto cada um recupera antes de confirmar.', spot: 'Planejar descanso do grupo' }] },
  { title: 'Pronto para jogar', intro: 'Cibernética, Rituais e Economia funcionam do mesmo jeito: prévia, conferência e confirmação.', items: [
    { text: 'Travou em alguma tela? Procure “Como funciona?” no começo dela.' },
    { text: 'O tutorial continua no fim do menu, em “Tutorial”.' }] },
];

const player: Step[] = [
  { title: 'Como o site funciona', intro: 'O menu da esquerda abre cada parte da campanha. Você vê só o que seu personagem sabe.', items: [
    { text: 'Botões que começam com “Prévia” ou “Revisar” só mostram o que vai acontecer. Nada muda até você confirmar na janela seguinte.' },
    { text: 'O que o mestre muda aparece sozinho, sem recarregar a página.' }] },
  { title: 'Conheça sua ficha', tab: 'Fichas', intro: 'Clique no seu personagem para abrir a ficha.', items: [
    { text: 'No alto ficam HP e Energy. Logo abaixo, atributos, perícias, maestrias e talentos.', spot: 'Ficha mecânica', needs: sheet },
    { text: 'Distribua os pontos livres e peça a prévia antes de confirmar.', spot: 'Atributos e perícias', needs: sheet }] },
  { title: 'Acompanhe a sessão', tab: 'Mesa', intro: 'Durante o jogo, fique aqui: seus recursos, o mapa, o combate e os testes na mesma página.', items: [
    { text: 'Role um teste escolhendo a perícia. O servidor soma o resto.', spot: 'Testes', needs: 'Os testes aparecem quando sua ficha estiver inicializada.' }] },
  { title: 'Lute', tab: 'Combate', intro: 'O encontro aparece aqui quando o mestre começa um combate.', items: [
    { text: 'No seu turno, escolha ataque e alvo, revise os custos e confirme.' },
    { text: 'Se atacarem você, o site avisa em qualquer tela e espera sua reação.' }] },
  { title: 'Ande pelo mapa', tab: 'Arena', intro: 'Quando houver mapa, ele fica aqui.', items: [
    { text: 'Clique no destino e revise o trajeto. A linha mostra o caminho e o painel mostra o custo.' },
    { text: 'Arraste o fundo para deslocar o mapa e use os botões para aproximar.' }] },
  { title: 'Veja o que você carrega', tab: 'Inventário e catálogos', intro: 'Seus itens, munição e poderes conhecidos.', items: [
    { text: 'Travou em alguma tela? Procure “Como funciona?” no começo dela.' },
    { text: 'O tutorial continua no fim do menu, em “Tutorial”.' }] },
];

export const tutorialSteps = (gameMaster: boolean) => gameMaster ? master : player;

// Procura o trecho pelo texto, abre o que estiver fechado em volta e leva a tela até lá. Devolve o aviso quando ele não existe.
export async function showSpot({ spot, inside, needs }: Instruction): Promise<string | null> {
  if (inside) {
    [...document.querySelectorAll<HTMLElement>('#main .tabs button')].find(item => item.textContent === inside)?.click();
    await new Promise(resolve => setTimeout(resolve));
  }
  const place = [...document.querySelectorAll<HTMLElement>('#main :is(summary, legend, h2, h3)')].find(item => item.textContent?.trim() === spot && !item.closest('.tutorial'));
  if (!place) return needs ?? missing;
  for (let box = place.closest('details'); box; box = box.parentElement?.closest('details') ?? null) box.open = true;
  const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
  place.scrollIntoView({ block: 'start', behavior: calm ? 'auto' : 'smooth' });
  place.classList.add('tutorial-spot');
  setTimeout(() => place.classList.remove('tutorial-spot'), 4000);
  return null;
}
