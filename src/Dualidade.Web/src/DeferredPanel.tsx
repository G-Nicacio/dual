import { Component, Suspense, type ReactNode } from 'react';

// The navigation and the authoritative projection stay outside local lazy boundaries.
// A rejected chunk must not turn the entire portal into a blank screen.
export class DeferredPanel extends Component<{ label: string; children: ReactNode }, { failed: boolean }> {
  state = { failed: false };
  static getDerivedStateFromError() { return { failed: true }; }

  render() {
    const { label, children } = this.props;
    if (this.state.failed) return <div className="panel error" role="alert">
      <p>Não foi possível abrir {label}. Recarregue a página para tentar novamente.</p>
      <button type="button" onClick={() => location.reload()}>Recarregar página</button>
    </div>;
    return <Suspense fallback={<p role="status">Carregando {label}…</p>}>{children}</Suspense>;
  }
}
