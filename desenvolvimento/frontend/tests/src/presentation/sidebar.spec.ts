import { mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import AppShell from '@/presentation/layouts/AppShell.vue'
import { useSidebar } from '@/presentation/composables/useSidebar'

describe('menu lateral', () => {
  beforeEach(() => {
    const { expanded } = useSidebar()
    expanded.value = false
  })

  function mountShell() {
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/', component: AppShell }] })
    return mount(AppShell, { props: { activeNav: 'inicio' }, global: { plugins: [router], stubs: { RouterLink: { template: '<a><slot /></a>' } } } })
  }

  it('começa compacto (só ícones) e expande ao clicar, mostrando os rótulos', async () => {
    const w = mountShell()
    const sidebar = w.find('[data-test=sidebar]')
    expect(sidebar.classes()).not.toContain('is-expanded')
    expect(w.find('.sidebar-nav-label').exists()).toBe(false)
    expect(w.find('[data-test=sidebar-toggle]').attributes('title')).toBe('Expandir menu')

    await w.find('[data-test=sidebar-toggle]').trigger('click')

    expect(sidebar.classes()).toContain('is-expanded')
    expect(w.findAll('.sidebar-nav-label').map((l) => l.text())).toContain('Início')
    expect(w.findAll('.sidebar-nav-label').map((l) => l.text())).toContain('Configurações')
    expect(w.find('[data-test=sidebar-toggle]').attributes('title')).toBe('Recolher menu')
    expect(w.find('[data-test=sidebar-toggle]').attributes('aria-expanded')).toBe('true')
  })

  it('exibe Início, Projetos, IA, Usuários e Configurações', async () => {
    const w = mountShell()
    await w.find('[data-test=sidebar-toggle]').trigger('click')
    expect(w.findAll('.sidebar-nav-label').map((l) => l.text())).toEqual(['Início', 'Projetos', 'IA', 'Usuários', 'Configurações'])
  })

  it('recolhe de novo e lembra a escolha no navegador', async () => {
    const w = mountShell()
    await w.find('[data-test=sidebar-toggle]').trigger('click')
    expect(localStorage.getItem('kronyx.sidebar.expanded')).toBe('true')
    await w.find('[data-test=sidebar-toggle]').trigger('click')
    expect(w.find('[data-test=sidebar]').classes()).not.toContain('is-expanded')
    expect(localStorage.getItem('kronyx.sidebar.expanded')).toBe('false')
  })
})
