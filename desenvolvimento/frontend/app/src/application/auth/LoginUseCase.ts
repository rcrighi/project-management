import { Credentials } from '@/domain/auth/Credentials'
import type { AuthRepository, Session, SessionStorage } from '@/domain/auth/AuthRepository'

export class Login {
  constructor(
    private readonly repository: AuthRepository,
    private readonly storage: SessionStorage,
  ) {}

  async execute(login: string, password: string): Promise<Session> {
    const session = await this.repository.login(Credentials.create(login, password))
    this.storage.save(session)
    return session
  }
}
