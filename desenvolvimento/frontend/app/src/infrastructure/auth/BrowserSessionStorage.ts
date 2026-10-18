import type { Session, SessionStorage } from '@/domain/auth/AuthRepository'

const KEY = 'kronyx.session'

export class BrowserSessionStorage implements SessionStorage {
  constructor(private readonly store: Storage = localStorage) {}

  save(session: Session): void {
    this.store.setItem(KEY, JSON.stringify(session))
  }

  /** Retorna null quando não há sessão, ela está corrompida ou o token expirou. */
  load(): Session | null {
    const raw = this.store.getItem(KEY)
    if (!raw) return null
    try {
      const session = JSON.parse(raw) as Session
      if (!session.token || (session.expiresAt && new Date(session.expiresAt) <= new Date())) {
        this.clear()
        return null
      }
      return session
    } catch {
      this.clear()
      return null
    }
  }

  clear(): void {
    this.store.removeItem(KEY)
  }
}
