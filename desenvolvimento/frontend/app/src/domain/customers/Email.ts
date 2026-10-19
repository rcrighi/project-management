import { DomainError } from '../shared/DomainError'
import { L } from '../shared/Localization'

export class Email {
  private constructor(public readonly value: string) {}

  static create(raw: string): Email {
    const value = (raw ?? '').trim().toLowerCase()
    if (!value || !/^[^\s@]+@[^\s@]+$/.test(value)) throw new DomainError(L('E-mail inválido.'))
    return new Email(value)
  }

  equals(other: Email): boolean {
    return this.value === other.value
  }
}
