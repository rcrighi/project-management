import { DomainError } from '../shared/DomainError'

export class Email {
  private constructor(public readonly value: string) {}

  static create(raw: string): Email {
    const value = (raw ?? '').trim().toLowerCase()
    if (!value || !/^[^\s@]+@[^\s@]+$/.test(value)) throw new DomainError('E-mail inválido.')
    return new Email(value)
  }

  equals(other: Email): boolean {
    return this.value === other.value
  }
}
