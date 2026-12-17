import { useEffect, useRef, type ReactNode, type RefObject } from 'react';

const help = {
  table: 'A mesa reúne recursos, arena e combate. Reação é uma escolha persistida: recarregar não a resolve. Pausa suspende ações voluntárias e o avanço do relógio. Fronteira segura é um estado sem reação, trajeto, recuperação, descanso ou efeito manual pendente. Corrigir restaura um trecho inteiro com prévia das ações dependentes; auditoria e rolagens consumidas permanecem. Migração excepcional altera definições aprovadas sem recarregar recursos. Nenhuma animação governa o servidor.',
  arena: 'O servidor calcula a rota no mapa percebido. Revise antes de confirmar. Paredes, volumes, terreno e altura afetam o caminho; a arte não define colisão. Reações e efeitos pausam o trajeto para nova revisão. As coordenadas também podem ser informadas pelo teclado.',
  combat: 'Revise os custos antes de confirmar. O servidor revalida a ação e só resolve o ataque após a escolha da reação. Janelas pendentes sobrevivem à reconexão; dados físicos exigem autorização do mestre.',
  diagnostic: 'Esta sala usa dados fictícios e não altera personagens ou campanhas reais. O servidor faz a rolagem somente após a confirmação.',
};
export function Help({ topic }: { topic: keyof typeof help }) {
  return <details className="help"><summary>Como funciona?</summary><p>{help[topic]}</p></details>;
}

export function Confirmation({ title, children, pending, onConfirm, onClose, returnFocusTo, confirmLabel = 'Confirmar rolagem' }: {
  title: string; children: ReactNode; pending: boolean; onConfirm: () => void; onClose: () => void;
  returnFocusTo: RefObject<HTMLElement | null>;
  confirmLabel?: string;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  const closeRef = useRef(onClose);
  closeRef.current = onClose;
  useEffect(() => {
    const previous = returnFocusTo.current;
    const dialog = ref.current!;
    dialog.showModal();
    return () => { dialog.close(); requestAnimationFrame(() => previous?.focus()); };
  }, [returnFocusTo]);
  return <dialog ref={ref} aria-labelledby="confirmation-title" onCancel={event => {
    event.preventDefault();
    if (!pending) closeRef.current();
  }}>
    <h2 id="confirmation-title">{title}</h2>{children}
    <div className="actions">
      <button autoFocus disabled={pending} onClick={onClose}>Cancelar</button>
      <button className="primary" disabled={pending} onClick={onConfirm}>{pending ? 'Confirmando…' : confirmLabel}</button>
    </div>
  </dialog>;
}
