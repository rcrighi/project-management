import { DomainError } from '../shared/DomainError'

export class Credentials {
  private constructor(
    public readonly login: string,
    public readonly password: string,
  ) {}

  static create(login: string, password: string): Credentials {
    const l = (login ?? '').trim()
    if (!l) throw new DomainError('Informe o login.')
    if (!password) throw new DomainError('Informe a senha.')
    return new Credentials(l, password)
  }
}
