import { DomainError } from '../shared/DomainError'
import { Email } from './Email'
import { L } from '../shared/Localization'

export interface CustomerProps {
  id: string
  name: string
  email: string
  createdAt: Date
}

export class Customer {
  private constructor(
    public readonly id: string,
    public readonly name: string,
    public readonly email: Email,
    public readonly createdAt: Date,
  ) {}

  static create(props: CustomerProps): Customer {
    const name = (props.name ?? '').trim()
    if (!name) throw new DomainError(L('O nome é obrigatório.'))
    return new Customer(props.id, name, Email.create(props.email), props.createdAt)
  }
}
