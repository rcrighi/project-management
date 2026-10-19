import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { actionInfo, type ApplyPlanResult, type Decision, type ScheduleAdjustment, type AssistantAction, type AssistantResult } from '@/domain/ai/Assistant'
import type { Project } from '@/domain/projects/Project'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type Deps = Pick<Container, 'runAssistant' | 'applySchedulePlan' | 'applyScheduleAdjustment' | 'listProjects'>

/** Executa as funções do assistente e, no caso do cronograma, cria a proposta no projeto escolhido. */
export function useAssistantRun(deps: Deps, getSelection: () => { accountId: string | null; model: string }) {
  const action = ref<AssistantAction>('CreateSchedule')
  const projectId = ref<string | null>(null)
  const input = ref('')
  /** Análises técnicas: repositório do projeto a analisar ('' = todos). */
  const repositoryUrl = ref('')
  const projects = ref<Project[]>([])
  const result = ref<AssistantResult | null>(null)
  const running = ref(false)
  const elapsed = ref(0)
  const error = ref('')

  const targetProjectId = ref<string | null>(null)
  const applying = ref(false)
  const applied = ref<(ApplyPlanResult & { projectId: string }) | null>(null)
  const applyError = ref('')

  /** Decisão do gerente sobre cada ajuste da revisão (aprovar aplica na hora; rejeitar só descarta). */
  const decisions = ref<Record<string, Decision>>({})
  const reviewProject = ref<string | null>(null)

  const info = computed(() => actionInfo(action.value))
  const repositories = computed(() => projects.value.find((p) => p.id === projectId.value)?.repositories ?? [])
  watch(projectId, () => { repositoryUrl.value = '' })
  let timer: ReturnType<typeof setInterval> | undefined
  const stopTimer = () => { if (timer) clearInterval(timer); timer = undefined }
  onBeforeUnmount(stopTimer)

  async function loadProjects() {
    try {
      projects.value = (await deps.listProjects.execute({ search: '', groupId: null, page: 1, pageSize: 100 })).items
    } catch {
      projects.value = [] // a escolha de projeto fica vazia; o erro aparece ao executar
    }
  }

  function select(next: AssistantAction) {
    if (running.value) return
    action.value = next
    result.value = null
    error.value = ''
    applied.value = null
    applyError.value = ''
    decisions.value = {}
  }

  async function run() {
    const sel = getSelection()
    error.value = ''
    applied.value = null
    applyError.value = ''
    decisions.value = {}
    running.value = true
    elapsed.value = 0
    stopTimer()
    timer = setInterval(() => { elapsed.value++ }, 1000)
    try {
      result.value = null
      result.value = await deps.runAssistant.execute({ accountId: sel.accountId ?? '', model: sel.model, action: action.value, projectId: projectId.value, input: input.value, repositoryUrl: info.value.repositories ? repositoryUrl.value : null })
      targetProjectId.value = projectId.value ?? targetProjectId.value
      reviewProject.value = projectId.value
    } catch (e) {
      error.value = e instanceof Error ? e.message : tl('Não foi possível executar o assistente.')
    } finally {
      running.value = false
      stopTimer()
    }
  }

  const setDecision = (id: string, d: Decision) => { decisions.value = { ...decisions.value, [id]: d } }

  async function approve(adjustment: ScheduleAdjustment) {
    if (decisions.value[adjustment.id]?.status === 'applying') return
    setDecision(adjustment.id, { status: 'applying' })
    try {
      const result = await deps.applyScheduleAdjustment.execute(reviewProject.value, adjustment)
      setDecision(adjustment.id, { status: 'applied', result })
    } catch (e) {
      setDecision(adjustment.id, { status: 'failed', error: e instanceof Error ? e.message : tl('Não foi possível aplicar o ajuste.') })
    }
  }

  const reject = (adjustment: ScheduleAdjustment) => setDecision(adjustment.id, { status: 'rejected' })
  const undoReject = (adjustment: ScheduleAdjustment) => setDecision(adjustment.id, { status: 'pending' })

  async function apply() {
    if (!result.value?.plan) return
    applying.value = true
    applyError.value = ''
    try {
      const target = targetProjectId.value
      const done = await deps.applySchedulePlan.execute(target, result.value.plan)
      applied.value = { ...done, projectId: target! }
    } catch (e) {
      applyError.value = e instanceof Error ? e.message : tl('Não foi possível criar o cronograma.')
    } finally {
      applying.value = false
    }
  }

  return { action, info, projectId, input, repositoryUrl, repositories, projects, result, running, elapsed, error, targetProjectId, applying, applied, applyError, decisions, reviewProject, approve, reject, undoReject, loadProjects, select, run, apply }
}
