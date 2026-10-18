import type { Credentials } from './Credentials'

export interface Session {
  token: string
  name: string
  login: string
  expiresAt: string
}

export interface AuthRepository {
  login(credentials: Credentials): Promise<Session>
}

export interface SessionStorage {
  save(session: Session): void
  load(): Session | null
  clear(): void
}
