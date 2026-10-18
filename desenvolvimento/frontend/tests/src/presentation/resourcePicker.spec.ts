import { mount } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'
import ResourcePicker from '@/presentation/components/ResourcePicker.vue'

const options = [
  { id: '1', name: 'Ana', role: 'Dev', hourlyRate: 100 },
  { id: '2', name: 'Bia', role: '', hourlyRate: 50 },
]
const pop = () => document.querySelector('[data-test=resource-popover]')
const boxes = () => [...document.querySelectorAll<HTMLInputElement>('[data-test=resource-option] input, [data-test=resource-orphan] input')]

describe('ResourcePicker', () => {
  afterEach(() => { document.body.innerHTML = '' })

  it('mostra os recursos do projeto, marca os já vinculados e grava ao fechar', async () => {
    const w = mount(ResourcePicker, { props: { modelValue: 'Ana', options }, attachTo: document.body })
    await w.get('[data-test=resource-picker]').trigger('click')

    expect(boxes().map((b) => b.checked)).toEqual([true, false])
    boxes()[1].click()
    await w.vm.$nextTick()
    document.querySelector<HTMLElement>('.rp-backdrop')!.click()
    await w.vm.$nextTick()

    expect(pop()).toBeNull()
    expect(w.emitted('commit')).toEqual([['Ana, Bia']])
  })

  it('não emite quando nada mudou', async () => {
    const w = mount(ResourcePicker, { props: { modelValue: 'Ana', options }, attachTo: document.body })
    await w.get('[data-test=resource-picker]').trigger('click')
    document.querySelector<HTMLElement>('.rp-backdrop')!.click()
    expect(w.emitted('commit')).toBeUndefined()
  })

  it('nome sem cadastro continua listado e pode ser removido', async () => {
    const w = mount(ResourcePicker, { props: { modelValue: 'Ana, Fulano', options }, attachTo: document.body })
    await w.get('[data-test=resource-picker]').trigger('click')

    expect(document.querySelectorAll('[data-test=resource-orphan]')).toHaveLength(1)
    boxes()[2].click()
    await w.vm.$nextTick()
    document.querySelector<HTMLElement>('.rp-backdrop')!.click()

    expect(w.emitted('commit')).toEqual([['Ana']])
  })

  it('projeto sem recursos avisa e oferece o cadastro', async () => {
    const w = mount(ResourcePicker, { props: { modelValue: '', options: [] }, attachTo: document.body })
    await w.get('[data-test=resource-picker]').trigger('click')

    expect(pop()!.textContent).toContain('Nenhum recurso cadastrado neste projeto.')
    document.querySelector<HTMLElement>('[data-test=manage-resources]')!.click()
    expect(w.emitted('manage')).toHaveLength(1)
  })

  it('permite digitar um recurso novo (Enter), que vai junto na seleção para ser cadastrado', async () => {
    const w = mount(ResourcePicker, { props: { modelValue: 'Ana', options }, attachTo: document.body })
    await w.get('[data-test=resource-picker]').trigger('click')
    const input = document.querySelector<HTMLInputElement>('[data-test=resource-new]')!
    input.value = 'Caio'
    input.dispatchEvent(new Event('input'))
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }))
    await w.vm.$nextTick()

    expect(document.querySelector('[data-test=resource-orphan]')!.textContent).toContain('Caio')
    document.querySelector<HTMLElement>('.rp-backdrop')!.click()
    expect(w.emitted('commit')).toEqual([['Ana, Caio']])
  })

  it('Enter com vários nomes: marca o existente e cadastra o novo', async () => {
    const w = mount(ResourcePicker, { props: { modelValue: '', options }, attachTo: document.body })
    await w.get('[data-test=resource-picker]').trigger('click')
    const input = document.querySelector<HTMLInputElement>('[data-test=resource-new]')!
    input.value = 'bia; Dora'
    input.dispatchEvent(new Event('input'))
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }))
    await w.vm.$nextTick()
    document.querySelector<HTMLElement>('.rp-backdrop')!.click()

    expect(w.emitted('commit')).toEqual([['Bia, Dora']])
  })

  it('a busca filtra por nome ou função e não cadastra nada ao fechar', async () => {
    const w = mount(ResourcePicker, { props: { modelValue: '', options }, attachTo: document.body })
    await w.get('[data-test=resource-picker]').trigger('click')
    const input = document.querySelector<HTMLInputElement>('[data-test=resource-new]')!
    input.value = 'dev'
    input.dispatchEvent(new Event('input'))
    await w.vm.$nextTick()

    expect([...document.querySelectorAll('[data-test=resource-option] .rp-name')].map((n) => n.textContent)).toEqual(['Ana'])
    document.querySelector<HTMLElement>('.rp-backdrop')!.click()
    expect(w.emitted('commit')).toBeUndefined()
  })

  it('busca sem resultado oferece cadastrar e vincular o texto', async () => {
    const w = mount(ResourcePicker, { props: { modelValue: '', options }, attachTo: document.body })
    await w.get('[data-test=resource-picker]').trigger('click')
    const input = document.querySelector<HTMLInputElement>('[data-test=resource-new]')!
    input.value = 'Zeca'
    input.dispatchEvent(new Event('input'))
    await w.vm.$nextTick()
    document.querySelector<HTMLElement>('[data-test=resource-new-add]')!.click()
    await w.vm.$nextTick()
    document.querySelector<HTMLElement>('[data-test=resource-done]')!.click()

    expect(w.emitted('commit')).toEqual([['Zeca']])
  })

  it('cadastro rápido: digitar o nome e Enter cadastra na hora, vincula e avisa o valor/hora', async () => {
    const created: string[] = []
    const quickCreate = async (name: string) => { created.push(name); return { id: 'x', name, role: '', hourlyRate: 0 } }
    const w = mount(ResourcePicker, { props: { modelValue: '', options, quickCreate }, attachTo: document.body })
    await w.get('[data-test=resource-picker]').trigger('click')
    const input = document.querySelector<HTMLInputElement>('[data-test=resource-new]')!
    input.value = 'Zeca'
    input.dispatchEvent(new Event('input'))
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }))
    await new Promise((r) => setTimeout(r))
    await w.vm.$nextTick()

    expect(created).toEqual(['Zeca'])
    expect(document.querySelector('[data-test=resource-notice]')!.textContent).toContain('Zeca cadastrado com valor/hora R$ 0,00')
    expect(document.querySelector('[data-test=resource-count]')!.textContent).toContain('1 selecionado')
    document.querySelector<HTMLElement>('[data-test=resource-done]')!.click()
    expect(w.emitted('commit')).toEqual([['Zeca']])
  })

  it('cadastro rápido: mostra o erro da API e não vincula', async () => {
    const quickCreate = async () => { throw new Error('Já existe um recurso com este nome neste projeto.') }
    const w = mount(ResourcePicker, { props: { modelValue: '', options, quickCreate }, attachTo: document.body })
    await w.get('[data-test=resource-picker]').trigger('click')
    const input = document.querySelector<HTMLInputElement>('[data-test=resource-new]')!
    input.value = 'Zeca'
    input.dispatchEvent(new Event('input'))
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }))
    await new Promise((r) => setTimeout(r))
    await w.vm.$nextTick()

    expect(document.querySelector('[data-test=resource-problem]')!.textContent).toContain('Já existe')
    document.querySelector<HTMLElement>('[data-test=resource-done]')!.click()
    expect(w.emitted('commit')).toBeUndefined()
  })
})
