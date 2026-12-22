// La liaison WebSocket avec l'agent : hello avec le jeton de session, snapshot, ping toutes les 5 s,
// coupure après 15 s de silence, reconnexion automatique (1 s, 2 s, 4 s… jusqu'à 5 s).
import { PROTO_VERSION, encodeMessage, parseMessage, type ClientMessage, type Message } from '../protocol/messages'

export type LinkStatus = 'connecting' | 'online' | 'offline' | 'rejected'

/** Le strict nécessaire d'un WebSocket, pour pouvoir le remplacer dans les tests. */
export interface SocketLike {
  send(data: string): void
  close(): void
  onopen: (() => void) | null
  onmessage: ((e: { data: unknown }) => void) | null
  onclose: (() => void) | null
  onerror: (() => void) | null
}

export interface LinkOptions {
  url: string
  token: string
  firmware: string
  onMessage: (m: Message) => void
  onStatus: (s: LinkStatus) => void
  /** Message réellement parti : l'écran peut en montrer l'effet sans attendre la réponse. */
  onSent?: (m: ClientMessage) => void
  socketFactory?: (url: string) => SocketLike
}

export const PING_EVERY_MS = 5_000
export const IDLE_TIMEOUT_MS = 15_000
export const CONNECT_TIMEOUT_MS = 8_000
export const MAX_BACKOFF_MS = 5_000

export class AgentLink {
  private socket: SocketLike | null = null
  private status: LinkStatus = 'offline'
  private lastRx = 0
  private backoff = 1_000
  private retry: ReturnType<typeof setTimeout> | null = null
  private pinger: ReturnType<typeof setInterval> | null = null
  private connecting: ReturnType<typeof setTimeout> | null = null
  private stopped = true

  constructor(private readonly o: LinkOptions) {}

  start(): void {
    this.stopped = false
    this.open()
  }

  stop(): void {
    this.stopped = true
    this.teardown()
    this.setStatus('offline')
  }

  /** Retour au premier plan : iOS a pu couper la liaison sans le dire, on la rouvre tout de suite. */
  resume(): void {
    if (this.stopped) return
    this.teardown()
    this.backoff = 1_000
    this.open()
  }

  send(m: ClientMessage): void {
    if (this.status !== 'online' || !this.socket) return
    this.socket.send(encodeMessage(m))
    this.o.onSent?.(m)
  }

  private open(): void {
    this.setStatus('connecting')
    const socket = (this.o.socketFactory ?? ((u) => new WebSocket(u) as unknown as SocketLike))(this.o.url)
    this.socket = socket
    // Agent éteint ou réseau muet : iOS peut attendre plus d'une minute avant de le dire.
    this.connecting = setTimeout(() => this.lost(socket), CONNECT_TIMEOUT_MS)

    socket.onopen = () => {
      this.lastRx = Date.now()
      socket.send(
        encodeMessage({
          t: 'hello',
          d: { fw: this.o.firmware, proto: PROTO_VERSION, kind: 'web', token: this.o.token },
        }),
      )
    }

    socket.onmessage = (e) => {
      this.lastRx = Date.now()
      const r = parseMessage(String(e.data))
      if (!r.ok) {
        console.debug('[clicky] message ignoré :', r.error)
        return
      }
      const m = r.msg
      if (m.t === 'err') {
        if (m.d.code === 'auth') {
          this.stopped = true // inutile de réessayer avec un jeton refusé
          this.setStatus('rejected')
        }
        return
      }
      if (m.t === 'ping') {
        socket.send(encodeMessage({ t: 'pong', d: m.d }))
        return
      }
      if (m.t === 'pong') return
      if (m.t === 'snapshot') {
        this.backoff = 1_000
        this.stopConnecting()
        this.startPinger(socket)
        this.setStatus('online')
      }
      this.o.onMessage(m)
    }

    socket.onclose = () => this.lost(socket)
    socket.onerror = () => socket.close()
  }

  /** Liaison perdue : on n'attend pas que le navigateur confirme la fermeture pour réessayer. */
  private lost(socket: SocketLike): void {
    if (this.socket !== socket) return
    this.teardown()
    if (this.status !== 'rejected') this.setStatus('offline')
    if (!this.stopped) {
      this.retry = setTimeout(() => this.open(), this.backoff)
      this.backoff = Math.min(this.backoff * 2, MAX_BACKOFF_MS)
    }
  }

  private stopConnecting(): void {
    if (this.connecting) clearTimeout(this.connecting)
    this.connecting = null
  }

  private startPinger(socket: SocketLike): void {
    this.stopPinger()
    this.pinger = setInterval(() => {
      if (Date.now() - this.lastRx > IDLE_TIMEOUT_MS) {
        this.lost(socket) // plus de nouvelles : on raccroche et on relance
        return
      }
      socket.send(encodeMessage({ t: 'ping', d: { ts: Date.now() } }))
    }, PING_EVERY_MS)
  }

  private stopPinger(): void {
    if (this.pinger) clearInterval(this.pinger)
    this.pinger = null
  }

  private teardown(): void {
    this.stopPinger()
    this.stopConnecting()
    if (this.retry) clearTimeout(this.retry)
    this.retry = null
    const s = this.socket
    this.socket = null
    if (s) {
      s.onopen = s.onmessage = s.onclose = s.onerror = null
      s.close()
    }
  }

  private setStatus(s: LinkStatus): void {
    if (s === this.status) return
    this.status = s
    this.o.onStatus(s)
  }
}
