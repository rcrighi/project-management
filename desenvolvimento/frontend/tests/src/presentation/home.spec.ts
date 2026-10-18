import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { GetDashboardOverview } from '@/application/dashboard/GetDashboardOverview'
import { emptyOverview } from '@/domain/dashboard/DashboardOverview'
import { HttpDashboardRepository } from '@/infrastructure/dashboard/HttpDashboardRepository'
import StatCard from '@/presentation/components/StatCard.vue'
import { useDashboard } from '@/presentation/composables/useDashboard'
import { InMemoryCustomerRepository } from '../support'

describe('HttpDashboardRepository', () => {
  it('conta clientes e mantém os demais indicadores em zero', async () => {
    const customers = new InMemoryCustomerRepository()
    await customers.create({ name: 'Ana', email: 'a@b.c' })
    await customers.create({ name: 'Bia', email: 'b@b.c' })
    const o = await new GetDashboardOverview(new HttpDashboardRepository(customers)).execute()
    expect(o.customers).toEqual({ active: 2, total: 2 })
    expect(o.flows).toEqual({ published: 0, active: 0 })
  })
})

describe('useDashboard', () => {
  it('carrega a visão geral e registra a hora de atualização', async () => {
    const execute = vi.fn().mockResolvedValue({ ...emptyOverview(), customers: { active: 3, total: 4 } })
    const s = useDashboard({ getDashboardOverview: { execute } as unknown as GetDashboardOverview })
    await s.refresh()
    expect(s.overview.value.customers.active).toBe(3)
    expect(s.updatedAt.value).toBeInstanceOf(Date)
    expect(s.loading.value).toBe(false)
  })

  it('expõe o erro quando o serviço falha', async () => {
    const execute = vi.fn().mockRejectedValue(new Error('fora do ar'))
    const s = useDashboard({ getDashboardOverview: { execute } as unknown as GetDashboardOverview })
    await s.refresh()
    expect(s.error.value).toBe('fora do ar')
  })
})

describe('StatCard', () => {
  it('mostra valor, dica, e estado de erro', async () => {
    const w = mount(StatCard, { props: { label: 'Fluxos', value: 5, hint: '5 ativos' } })
    expect(w.find('[data-test=value]').text()).toBe('5')
    expect(w.text()).toContain('5 ativos')
    await w.setProps({ error: 'x' })
    expect(w.text()).toContain('Serviço indisponível')
  })
})

describe('HomeView', () => {
  it('renderiza o painel executivo dentro do shell', async () => {
    const { default: HomeView } = await import('@/presentation/views/HomeView.vue')
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/', component: HomeView }, { path: '/home', component: HomeView }] })
    const w = mount(HomeView, { global: { plugins: [router], stubs: { RouterLink: true } } })
    await flushPromises()
    expect(w.text()).toContain('Painel executivo')
    expect(w.find('[data-test=hero]').exists()).toBe(true)
    expect(w.text()).toContain('Portfólio de projetos')
    expect(w.text()).toContain('Atenção imediata')
    expect(w.text()).toContain('Copyright © 2026')
  })
})
