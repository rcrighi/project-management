import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import {
  CreateCustomer,
  DeleteCustomer,
  ListCustomers,
  UpdateCustomer,
} from '@/application/customers/CustomerUseCases'
import CustomerForm from '@/presentation/components/CustomerForm.vue'
import CustomerList from '@/presentation/components/CustomerList.vue'
import { useCustomers } from '@/presentation/composables/useCustomers'
import { InMemoryCustomerRepository, makeCustomer } from '../support'

function setup() {
  const repo = new InMemoryCustomerRepository()
  const state = useCustomers({
    listCustomers: new ListCustomers(repo),
    createCustomer: new CreateCustomer(repo),
    updateCustomer: new UpdateCustomer(repo),
    deleteCustomer: new DeleteCustomer(repo),
  })
  return { repo, ...state }
}

describe('useCustomers', () => {
  it('carrega, cria, atualiza e remove', async () => {
    const s = setup()
    await s.create({ name: 'Ana', email: 'a@b.c' })
    expect(s.customers.value).toHaveLength(1)
    await s.update('1', { name: 'Bia', email: 'b@b.c' })
    expect(s.customers.value[0].name).toBe('Bia')
    await s.remove('1')
    expect(s.customers.value).toEqual([])
    expect(s.loading.value).toBe(false)
  })

  it('expõe erro de domínio sem lançar', async () => {
    const s = setup()
    await s.create({ name: '', email: 'a@b.c' })
    expect(s.error.value).toBe('O nome é obrigatório.')
  })
})

describe('CustomerList', () => {
  it('mostra estado vazio', () => {
    const w = mount(CustomerList, { props: { customers: [] } })
    expect(w.find('[data-test=empty]').exists()).toBe(true)
  })

  it('lista clientes e emite eventos', async () => {
    const c = makeCustomer()
    const w = mount(CustomerList, { props: { customers: [c] } })
    expect(w.text()).toContain('Ana — ana@x.com')
    await w.find('[data-test=edit]').trigger('click')
    await w.find('[data-test=remove]').trigger('click')
    expect(w.emitted('edit')?.[0]).toEqual([c])
    expect(w.emitted('remove')?.[0]).toEqual([c])
  })
})

describe('CustomerForm', () => {
  it('emite os dados e limpa os campos ao criar', async () => {
    const w = mount(CustomerForm)
    await w.find('[data-test=name]').setValue('Ana')
    await w.find('[data-test=email]').setValue('a@b.c')
    await w.find('form').trigger('submit')
    await flushPromises()
    expect(w.emitted('submit')?.[0]).toEqual([{ name: 'Ana', email: 'a@b.c' }])
    expect((w.find('[data-test=name]').element as HTMLInputElement).value).toBe('')
  })

  it('preenche valores iniciais e permite cancelar na edição', async () => {
    const w = mount(CustomerForm, { props: { initial: { name: 'Ana', email: 'a@b.c' } } })
    expect((w.find('[data-test=name]').element as HTMLInputElement).value).toBe('Ana')
    expect(w.find('[data-test=submit]').text()).toBe('Salvar')
    await w.find('[data-test=cancel]').trigger('click')
    expect(w.emitted('cancel')).toHaveLength(1)
  })
})
