import type { AuthRepository, Session } from '@/domain/auth/AuthRepository'
import type { Credentials } from '@/domain/auth/Credentials'
import type { HttpClient } from '../http/HttpClient'

export class HttpAuthRepository implements AuthRepository {
  constructor(private readonly http: HttpClient) {}

  async login(credentials: Credentials): Promise<Session> {
    return this.http.request<Session>('POST', '/api/auth/login', {
      login: credentials.login,
      password: credentials.password,
    })
  }
}
