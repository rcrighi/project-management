import { beforeEach, describe, expect, it } from 'vitest'
import {
  CreateCustomer,
  DeleteCustomer,
  ListCustomers,
  UpdateCustomer,
} from '@/application/customers/CustomerUseCases'
import { InMemoryCustomerRepository } from '../support'

describe('casos de uso de clientes', () => {
  let repo: InMemoryCustomerRepository
  beforeEach(() => {
    repo = new InMemoryCustomerRepository()
  })

  it('cria e lista clientes normalizando os dados', async () => {
    await new CreateCustomer(repo).execute({ name: ' Ana ', email: 'ANA@x.com' })
    const [c] = await new ListCustomers(repo).execute()
    expect(c.name).toBe('Ana')
    expect(c.email.value).toBe('ana@x.com')
  })

  it('não chega ao repositório com dados inválidos', async () => {
    await expect(new CreateCustomer(repo).execute({ name: '', email: 'a@b.c' })).rejects.toThrow()
    expect(repo.items).toHaveLength(0)
  })

  it('atualiza cliente', async () => {
    await new CreateCustomer(repo).execute({ name: 'Ana', email: 'a@b.c' })
    const updated = await new UpdateCustomer(repo).execute('1', { name: 'Bia', email: 'b@b.c' })
    expect(updated.name).toBe('Bia')
  })

  it('remove cliente', async () => {
    await new CreateCustomer(repo).execute({ name: 'Ana', email: 'a@b.c' })
    await new DeleteCustomer(repo).execute('1')
    expect(await new ListCustomers(repo).execute()).toEqual([])
  })
})
