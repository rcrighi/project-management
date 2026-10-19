import { ref } from 'vue'
import type { Customer } from '@/domain/customers/Customer'
import type { CustomerData } from '@/domain/customers/CustomerRepository'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type CustomerUseCases = Pick<
  Container,
  'listCustomers' | 'createCustomer' | 'updateCustomer' | 'deleteCustomer'
>

export function useCustomers(useCases: CustomerUseCases) {
  const customers = ref<Customer[]>([])
  const loading = ref(false)
  const error = ref<string | null>(null)

  async function run<T>(action: () => Promise<T>): Promise<T | undefined> {
    loading.value = true
    error.value = null
    try {
      return await action()
    } catch (e) {
      error.value = e instanceof Error ? e.message : tl('Erro inesperado.')
      return undefined
    } finally {
      loading.value = false
    }
  }

  const load = () =>
    run(async () => {
      customers.value = await useCases.listCustomers.execute()
    })

  const create = (data: CustomerData) =>
    run(async () => {
      await useCases.createCustomer.execute(data)
      customers.value = await useCases.listCustomers.execute()
    })

  const update = (id: string, data: CustomerData) =>
    run(async () => {
      await useCases.updateCustomer.execute(id, data)
      customers.value = await useCases.listCustomers.execute()
    })

  const remove = (id: string) =>
    run(async () => {
      await useCases.deleteCustomer.execute(id)
      customers.value = customers.value.filter((c) => c.id !== id)
    })

  return { customers, loading, error, load, create, update, remove }
}
