import { mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import type { ApplyAdjustmentResult, Decision, ScheduleAdjustment, ScheduleReview } from '@/domain/ai/Assistant'
import ScheduleReviewPanel from '@/presentation/components/ScheduleReviewPanel.vue'
import { useAssistantRun } from '@/presentation/composables/useAssistantRun'

const adjustment = (id: string, over: Partial<ScheduleAdjustment> = {}): ScheduleAdjustment => ({
  id, type: 'ChangeDuration', title: `Ajuste ${id}`, rationale: 'porque sim', taskId: `t-${id}`, taskRow: 3, taskName: 'Backend',
  durationDays: 8, start: null, resources: null, predecessorId: null, predecessorRow: null, predecessorName: null, lagDays: null,
  newTaskName: null, newTaskNotes: null, currentText: '5 dias úteis', proposedText: '8 dias úteis', expectedCurrent: '5', ...over,
})

const review: ScheduleReview = {
  summary: 'Cronograma apertado.', discarded: 2,
  risks: [{ title: 'Backend subestimado', severity: 'High', description: 'Estimativa curta.', evidence: 'Impactos abertos', rows: [3] }],
  adjustments: [adjustment('a'), adjustment('b', { type: 'AddTask', title: 'Incluir buffer' })],
}
const applyResult: ApplyAdjustmentResult = { message: 'ok', projectFinishBefore: '2026-11-20', projectFinishAfter: '2026-11-25', taskFinishBefore: '2026-11-10', taskFinishAfter: '2026-11-13' }

function setup(execute: ReturnType<typeof vi.fn>) {
  let s!: ReturnType<typeof useAssistantRun>
  const C = defineComponent({ setup() { s = useAssistantRun({ applyScheduleAdjustment: { execute }, runAssistant: { execute: vi.fn() }, applySchedulePlan: { execute: vi.fn() }, listProjects: { execute: vi.fn() } } as never, () => ({ accountId: 'a', model: 'm' })); return () => h('div') } })
  mount(C)
  s.reviewProject.value = 'proj-1'
  return s
}

describe('useAssistantRun — aprovação de ajustes', () => {
  it('aprovar aplica só aquele ajuste, no projeto da revisão, e guarda o efeito', async () => {
    const execute = vi.fn().mockResolvedValue(applyResult)
    const s = setup(execute)
    await s.approve(review.adjustments[0])
    expect(execute).toHaveBeenCalledTimes(1)
    expect(execute).toHaveBeenCalledWith('proj-1', review.adjustments[0])
    expect(s.decisions.value.a).toEqual({ status: 'applied', result: applyResult })
    expect(s.decisions.value.b).toBeUndefined() // o outro continua pendente
  })

  it('falha fica visível e pode ser tentada de novo', async () => {
    const execute = vi.fn().mockRejectedValueOnce(new Error('O cronograma mudou desde a análise.')).mockResolvedValueOnce(applyResult)
    const s = setup(execute)
    await s.approve(review.adjustments[0])
    expect(s.decisions.value.a).toEqual({ status: 'failed', error: 'O cronograma mudou desde a análise.' })
    await s.approve(review.adjustments[0])
    expect(s.decisions.value.a.status).toBe('applied')
  })

  it('rejeitar não chama a API e pode ser desfeito', () => {
    const execute = vi.fn()
    const s = setup(execute)
    s.reject(review.adjustments[1])
    expect(s.decisions.value.b.status).toBe('rejected')
    s.undoReject(review.adjustments[1])
    expect(s.decisions.value.b.status).toBe('pending')
    expect(execute).not.toHaveBeenCalled()
  })
})

describe('ScheduleReviewPanel', () => {
  const mountPanel = (decisions: Record<string, Decision> = {}) =>
    mount(ScheduleReviewPanel, { props: { review, decisions, projectId: 'proj-1', model: 'm', durationMs: 1200 }, global: { stubs: { RouterLink: { template: '<a data-test="review-open-schedule"><slot /></a>' } } } })

  it('mostra resumo, riscos e um cartão por ajuste com antes → depois', () => {
    const w = mountPanel()
    expect(w.find('[data-test=review-summary]').text()).toBe('Cronograma apertado.')
    expect(w.findAll('[data-test=review-risk]')).toHaveLength(1)
    const cards = w.findAll('[data-test=review-adjustment]')
    expect(cards).toHaveLength(2)
    expect(cards[0].text()).toContain('5 dias úteis')
    expect(cards[0].text()).toContain('8 dias úteis')
    expect(w.text()).toContain('2 sugestão(ões) da IA foram descartadas')
    expect(w.text()).toContain('0/2')
  })

  it('emite aprovar/rejeitar do ajuste certo', async () => {
    const w = mountPanel()
    await w.findAll('[data-test=adj-approve]')[1].trigger('click')
    await w.findAll('[data-test=adj-reject]')[0].trigger('click')
    expect(w.emitted('approve')?.[0][0]).toMatchObject({ id: 'b' })
    expect(w.emitted('reject')?.[0][0]).toMatchObject({ id: 'a' })
  })

  it('mostra o efeito no término do projeto depois de aplicado e oferece abrir o cronograma', () => {
    const w = mountPanel({ a: { status: 'applied', result: applyResult } })
    expect(w.find('[data-test=adj-applied]').exists()).toBe(true)
    expect(w.find('[data-test=adj-effect]').text()).toContain('+5 dias corridos')
    expect(w.findAll('[data-test=adj-approve]')).toHaveLength(1) // só o pendente mantém os botões
    expect(w.find('[data-test=review-open-schedule]').exists()).toBe(true)
  })

  it('mostra o erro de um ajuste que falhou, com nova tentativa', () => {
    const w = mountPanel({ a: { status: 'failed', error: 'O cronograma mudou desde a análise.' } })
    expect(w.find('[data-test=adj-error]').text()).toContain('O cronograma mudou')
    expect(w.findAll('[data-test=adj-approve]')[0].text()).toBe('Tentar novamente')
  })

  it('avisa quando não há ajustes', () => {
    const w = mount(ScheduleReviewPanel, { props: { review: { ...review, adjustments: [], risks: [] }, decisions: {}, projectId: 'p', model: 'm', durationMs: 1 } })
    expect(w.find('[data-test=review-none]').exists()).toBe(true)
  })
})
