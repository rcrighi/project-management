import { mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'
import ProjectMenu from '@/presentation/components/ProjectMenu.vue'

const panel = () => document.querySelector('[data-test=project-menu]')
const items = () => [...document.querySelectorAll<HTMLButtonElement>('.pm-item')]

describe('ProjectMenu', () => {
  const mounted: VueWrapper[] = []
  afterEach(() => { mounted.splice(0).forEach((w) => w.unmount()); document.body.innerHTML = '' })
  const mountIt = () => {
    const w = mount(ProjectMenu, { props: { name: 'Portal do Cliente' }, attachTo: document.body })
    mounted.push(w)
    return w
  }

  it('abre o painel com o nome do projeto e todas as opções, em grupos', async () => {
    const w = mountIt()
    expect(panel()).toBeNull()
    await w.get('[data-test=menu-project]').trigger('click')

    expect(panel()).not.toBeNull()
    expect(document.querySelector('[data-test=project-menu-name]')!.textContent).toBe('Portal do Cliente')
    expect(items().map((i) => i.querySelector('b')!.textContent)).toEqual(['Cronograma', 'Board', 'Dashboard', 'Recursos', 'Custos', 'Notificações', 'Acompanhamento', 'Configuração'])
    expect([...document.querySelectorAll('.pm-group h4')].map((h) => h.textContent)).toEqual(['Acompanhamento', 'Financeiro', 'Comunicação', 'Análise', 'Configuração'])
    expect(w.get('[data-test=menu-project]').attributes('aria-expanded')).toBe('true')
  })

  it('Acompanhamento abre um submenu com Atualizações do projeto, que navega e fecha o painel', async () => {
    const w = mountIt()
    await w.get('[data-test=menu-project]').trigger('click')
    expect(document.querySelector('[data-test=followup-submenu]')).toBeNull()

    document.querySelector<HTMLButtonElement>('[data-test=followup-project]')!.click()
    await w.vm.$nextTick()
    expect([...document.querySelectorAll('[data-test=followup-submenu] b')].map((b) => b.textContent)).toEqual(['Atualizações do projeto'])

    document.querySelector<HTMLButtonElement>('[data-test=project-updates]')!.click()
    await w.vm.$nextTick()
    expect(w.emitted('go')).toEqual([['acompanhamento/atualizacoes']])
    expect(panel()).toBeNull()
  })

  it('o item Configuração fica no último grupo e abre a configuração do projeto', async () => {
    const w = mountIt()
    await w.get('[data-test=menu-project]').trigger('click')
    const last = [...document.querySelectorAll('.pm-group')].at(-1)!
    expect(last.querySelector('h4')!.textContent).toBe('Configuração')
    expect(last.querySelector('b')!.textContent).toBe('Configuração')
    document.querySelector<HTMLButtonElement>('[data-test=settings-project]')!.click()
    await w.vm.$nextTick()
    expect(w.emitted('go')).toEqual([['configuracoes']])
    expect(panel()).toBeNull()
  })

  it('escolher uma opção navega e fecha o painel', async () => {
    const w = mountIt()
    await w.get('[data-test=menu-project]').trigger('click')
    document.querySelector<HTMLButtonElement>('[data-test=expenses-project]')!.click()
    await w.vm.$nextTick()

    expect(w.emitted('go')).toEqual([['custos']])
    expect(panel()).toBeNull()
  })

  it('fecha com Esc, clicando fora e ao clicar de novo no botão', async () => {
    const w = mountIt()
    await w.get('[data-test=menu-project]').trigger('click')
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))
    await w.vm.$nextTick()
    expect(panel()).toBeNull()

    await w.get('[data-test=menu-project]').trigger('click')
    document.querySelector<HTMLElement>('.pm-backdrop')!.click()
    await w.vm.$nextTick()
    expect(panel()).toBeNull()

    await w.get('[data-test=menu-project]').trigger('click')
    await w.get('[data-test=menu-project]').trigger('click')
    expect(panel()).toBeNull()
    expect(w.emitted('go')).toBeUndefined()
  })

  it('setas navegam entre as opções (com volta circular)', async () => {
    const w = mountIt()
    await w.get('[data-test=menu-project]').trigger('click')
    await w.vm.$nextTick()
    expect(document.activeElement).toBe(items()[0])
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown' }))
    expect(document.activeElement).toBe(items()[1])
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp' }))
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp' }))
    expect(document.activeElement).toBe(items().at(-1)) // volta ao último (Configuração)
  })
})
