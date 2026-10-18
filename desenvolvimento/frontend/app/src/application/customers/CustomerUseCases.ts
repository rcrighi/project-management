import { Customer } from '@/domain/customers/Customer'
import type { CustomerData, CustomerRepository } from '@/domain/customers/CustomerRepository'

/** Valida as regras de domínio antes de enviar os dados ao repositório. */
const validate = (data: CustomerData): CustomerData => {
  const probe = Customer.create({ id: '', name: data.name, email: data.email, createdAt: new Date() })
  return { name: probe.name, email: probe.email.value }
}

export class ListCustomers {
  constructor(private readonly repository: CustomerRepository) {}
  async execute(): Promise<Customer[]> {
    return this.repository.list()
  }
}

export class CreateCustomer {
  constructor(private readonly repository: CustomerRepository) {}
  async execute(data: CustomerData): Promise<Customer> {
    return this.repository.create(validate(data))
  }
}

export class UpdateCustomer {
  constructor(private readonly repository: CustomerRepository) {}
  async execute(id: string, data: CustomerData): Promise<Customer> {
    return this.repository.update(id, validate(data))
  }
}

export class DeleteCustomer {
  constructor(private readonly repository: CustomerRepository) {}
  async execute(id: string): Promise<void> {
    return this.repository.remove(id)
  }
}
