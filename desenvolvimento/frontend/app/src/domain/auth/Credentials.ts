import { DomainError } from '../shared/DomainError'
import { L } from '../shared/Localization'

export class Credentials {
  private constructor(
    public readonly login: string,
    public readonly password: string,
  ) {}

  static create(login: string, password: string): Credentials {
    const l = (login ?? '').trim()
    if (!l) throw new DomainError(L('Informe o login.'))
    if (!password) throw new DomainError(L('Informe a senha.'))
    return new Credentials(l, password)
  }
}
