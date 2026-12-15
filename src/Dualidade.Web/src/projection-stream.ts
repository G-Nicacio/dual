import type { Mesa } from './mesa';
export type ProjectionPacket = { streamId: string; sequence: number; reset: boolean; snapshot: Mesa; events: { sequence: number; kind: string }[] };
export class ProjectionInbox {
  private stream = ''; private sequence = -1; private retired = new Set<string>();
  private waiting = false;
  constructor(private campaign: string) {}
  private gap(): 'gap' { this.waiting = true; return 'gap'; }
  accept(packet: ProjectionPacket): 'apply' | 'ignore' | 'gap' {
    if (packet.snapshot?.id !== this.campaign || !packet.streamId || !Number.isSafeInteger(packet.sequence) || packet.sequence < 0 || !Array.isArray(packet.events)) return this.gap();
    if (this.retired.has(packet.streamId)) return 'ignore';
    if (packet.reset) {
      if (packet.sequence !== 0 || packet.events.length !== 0) return this.gap();
      if (packet.streamId === this.stream) return 'ignore';
      if (this.stream) this.retired.add(this.stream);
      this.stream = packet.streamId; this.sequence = 0; this.waiting = false; return 'apply';
    }
    if (this.waiting) return 'ignore';
    if (packet.streamId !== this.stream) return this.gap();
    if (packet.sequence <= this.sequence) return 'ignore';
    if (packet.sequence !== this.sequence + 1 || packet.events.length !== 1 || packet.events[0].sequence !== packet.sequence) return this.gap();
    this.sequence = packet.sequence; return 'apply';
  }
}
