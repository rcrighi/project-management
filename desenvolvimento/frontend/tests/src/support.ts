import { Customer } from '@/domain/customers/Customer'
import type { CustomerData, CustomerRepository } from '@/domain/customers/CustomerRepository'

export function makeCustomer(over: Partial<{ id: string; name: string; email: string }> = {}): Customer {
  return Customer.create({
    id: over.id ?? '1',
    name: over.name ?? 'Ana',
    email: over.email ?? 'ana@x.com',
    createdAt: new Date('2025-01-01T00:00:00Z'),
  })
}

export class InMemoryCustomerRepository implements CustomerRepository {
  items: Customer[] = []
  private seq = 0

  async list() {
    return [...this.items]
  }
  async get(id: string) {
    const found = this.items.find((c) => c.id === id)
    if (!found) throw new Error('Cliente não encontrado.')
    return found
  }
  async create(data: CustomerData) {
    const c = makeCustomer({ id: String(++this.seq), ...data })
    this.items.push(c)
    return c
  }
  async update(id: string, data: CustomerData) {
    const c = makeCustomer({ id, ...data })
    this.items = this.items.map((i) => (i.id === id ? c : i))
    return c
  }
  async remove(id: string) {
    this.items = this.items.filter((c) => c.id !== id)
  }
}
