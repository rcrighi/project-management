import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import TaskChecklistPanel from '@/presentation/components/TaskChecklistPanel.vue'
import type { ChecklistItem } from '@/domain/checklists/Checklist'

const item = (n: number, over: Partial<ChecklistItem> = {}): ChecklistItem => ({
  id: `i${n}`, taskId: 't', title: `Passo ${n}`, status: 'Todo', position: n, createdAt: '2026-10-19T12:00:00Z', createdBy: 'ana', startedAt: null, completedAt: null, ...over,
})

const items = [
  item(1, { status: 'Done', startedAt: '2026-10-19T12:10:00Z', completedAt: '2026-10-19T12:45:00Z' }),
  item(2, { status: 'Doing', startedAt: '2026-10-19T13:00:00Z' }),
  item(3),
]

describe('TaskChecklistPanel', () => {
  it('mostra o resumo, o estado de cada passo e as datas de início e conclusão', () => {
    const w = mount(TaskChecklistPanel, { props: { items } })
    expect(w.find('[data-test=checklist-summary]').text()).toContain('1 de 3')
    const rows = w.findAll('[data-test=checklist-item]')
    expect(rows.map((r) => r.attributes('data-status'))).toEqual(['Done', 'Doing', 'Todo'])
    expect(rows[0].find('[data-test=checklist-started]').exists()).toBe(true)
    expect(rows[0].find('[data-test=checklist-completed]').exists()).toBe(true)
    expect(rows[0].find('[data-test=checklist-elapsed]').text()).toBe('35 min')
    expect(rows[1].find('[data-test=checklist-started]').exists()).toBe(true)
    expect(rows[1].find('[data-test=checklist-completed]').exists()).toBe(false)
    expect(rows[2].find('[data-test=checklist-started]').exists()).toBe(false)
  })

  it('adiciona pelo Enter e limpa o campo', async () => {
    const w = mount(TaskChecklistPanel, { props: { items: [] } })
    expect(w.find('[data-test=checklist-empty]').exists()).toBe(true)
    await w.find('[data-test=checklist-new]').setValue('  Novo passo  ')
    await w.find('form').trigger('submit')
    expect(w.emitted('add')).toEqual([[{ title: '  Novo passo  ', status: 'Todo' }]])
    expect((w.find('[data-test=checklist-new]').element as HTMLInputElement).value).toBe('')
    await w.find('form').trigger('submit')
    expect(w.emitted('add')).toHaveLength(1) // vazio não envia
  })

  it('inicia, conclui, reabre e marca/desmarca pelo círculo', async () => {
    const w = mount(TaskChecklistPanel, { props: { items } })
    const rows = w.findAll('[data-test=checklist-item]')
    await rows[2].find('[data-test=checklist-start]').trigger('click')
    await rows[1].find('[data-test=checklist-finish]').trigger('click')
    await rows[0].find('[data-test=checklist-reopen]').trigger('click')
    await rows[0].find('[data-test=checklist-toggle]').trigger('click') // concluída → a fazer
    await rows[2].find('[data-test=checklist-toggle]').trigger('click') // a fazer → concluída
    expect(w.emitted('update')).toEqual([
      ['i3', { title: 'Passo 3', status: 'Doing' }],
      ['i2', { title: 'Passo 2', status: 'Done' }],
      ['i1', { title: 'Passo 1', status: 'Doing' }],
      ['i1', { title: 'Passo 1', status: 'Todo' }],
      ['i3', { title: 'Passo 3', status: 'Done' }],
    ])
  })

  it('edita o título (Enter salva, sem mudança não envia) e confirma antes de excluir', async () => {
    const w = mount(TaskChecklistPanel, { props: { items }, attachTo: document.body })
    await w.findAll('[data-test=checklist-edit]')[0].trigger('click')
    const input = w.find('[data-test=checklist-edit-input]')
    await input.setValue('Passo renomeado')
    await input.trigger('keydown.enter')
    expect(w.emitted('update')).toEqual([['i1', { title: 'Passo renomeado', status: 'Done' }]])

    await w.findAll('[data-test=checklist-edit]')[1].trigger('click')
    await w.find('[data-test=checklist-edit-input]').trigger('keydown.enter') // sem mudança
    expect(w.emitted('update')).toHaveLength(1)

    await w.findAll('[data-test=checklist-delete]')[2].trigger('click')
    expect(w.emitted('remove')).toBeUndefined()
    await w.find('[data-test=checklist-delete-confirm]').trigger('click')
    expect(w.emitted('remove')).toEqual([['i3']])
    w.unmount()
  })

  it('filtra por estado', async () => {
    const w = mount(TaskChecklistPanel, { props: { items } })
    await w.findAll('.cl-filter')[2].trigger('click') // Em andamento
    expect(w.findAll('[data-test=checklist-item]').map((r) => r.attributes('data-status'))).toEqual(['Doing'])
  })
})
