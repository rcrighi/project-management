import { ref, type Ref } from 'vue'
import type { ImportedTask } from '@/domain/schedules/Interchange'
import type { Schedule } from '@/domain/schedules/Schedule'
import type { Container } from '@/infrastructure/di/container'
import { translate as tr, translateLiteral as tl } from '../i18n'

type ImportDeps = Pick<Container, 'addScheduleTask' | 'updateScheduleTask' | 'deleteScheduleTask' | 'indentScheduleTask' | 'outdentScheduleTask'>

export type ImportMode = 'append' | 'replace'

/**
 * Grava as tarefas lidas de um arquivo usando a mesma API da tela (uma operação por vez, cada uma
 * devolvendo o cronograma recalculado): cria as tarefas, ajusta a hierarquia e, por fim, preenche
 * os dados e as predecessoras, já com todos os ids conhecidos.
 */
export function useScheduleImport(deps: ImportDeps, projectId: string, schedule: Ref<Schedule | null>) {
  const running = ref(false)
  const done = ref(0)
  const total = ref(0)
  const stage = ref('')
  const warnings = ref<string[]>([])
  const error = ref('')
  const finished = ref(false)
  let cancelled = false

  const cancel = () => { cancelled = true }
  const reset = () => { running.value = false; done.value = total.value = 0; stage.value = ''; warnings.value = []; error.value = ''; finished.value = false; cancelled = false }

  async function run(tasks: ImportedTask[], mode: ImportMode): Promise<boolean> {
    reset()
    running.value = true
    const current = () => schedule.value?.tasks ?? []
    const step = (label: string) => { stage.value = label; done.value++ }
    const levels = tasks.reduce((n, t) => n + t.level, 0)
    total.value = (mode === 'replace' ? current().filter((t) => t.level === 0).length : 0) + tasks.length * 2 + levels

    try {
      if (mode === 'replace') {
        for (const t of current().filter((x) => x.level === 0)) {
          if (cancelled) throw new Error(tl('Importação cancelada.'))
          schedule.value = await deps.deleteScheduleTask.execute(projectId, t.id)
          step(tl('Removendo o cronograma atual'))
        }
      }

      // 1) cria as tarefas no fim, sempre no nível 0, e recua até o nível do arquivo
      const ids: string[] = []
      for (const [i, t] of tasks.entries()) {
        if (cancelled) throw new Error(tl('Importação cancelada.'))
        const before = new Set(current().map((x) => x.id))
        const lastRoot = [...current()].reverse().find((x) => x.level === 0)
        schedule.value = await deps.addScheduleTask.execute(projectId, { name: t.name, afterTaskId: lastRoot?.id ?? null, durationDays: t.durationDays })
        const created = current().find((x) => !before.has(x.id))
        if (!created) throw new Error(tl('Não foi possível criar a tarefa importada.'))
        ids.push(created.id)
        step(tr('scheduleImport.criandoTarefasNLength', { n: i + 1, length: tasks.length }))
        for (let l = 0; l < t.level; l++) {
          schedule.value = await deps.indentScheduleTask.execute(projectId, created.id)
          step('Ajustando a hierarquia')
        }
      }

      // 2) preenche os dados e as predecessoras
      for (const [i, t] of tasks.entries()) {
        if (cancelled) throw new Error(tl('Importação cancelada.'))
        const row = current().find((x) => x.id === ids[i])
        if (!row) continue
        const base = {
          name: t.name, durationDays: t.durationDays, start: t.start ?? row.start, percentComplete: t.percentComplete,
          resourceNames: t.resourceNames, notes: t.notes,
        }
        const predecessors = t.predecessors.map((p) => ({ taskId: ids[p.row - 1], type: p.type, lagDays: p.lagDays })).filter((p) => p.taskId)
        try {
          schedule.value = await deps.updateScheduleTask.execute(projectId, row.id, { ...base, predecessors })
        } catch (e) {
          if (!predecessors.length) { warnings.value.push(tr('scheduleImport.saveFailed', { name: t.name, reason: e instanceof Error ? e.message : tl('não foi possível salvar.') })); step(tl('Preenchendo os dados')); continue }
          try {
            schedule.value = await deps.updateScheduleTask.execute(projectId, row.id, { ...base, predecessors: [] })
            warnings.value.push(tr('scheduleImport.predecessorsNotApplied', { name: t.name, reason: e instanceof Error ? e.message : tl('vínculo inválido') }))
          } catch (e2) {
            warnings.value.push(tr('scheduleImport.saveFailed', { name: t.name, reason: e2 instanceof Error ? e2.message : tl('não foi possível salvar.') }))
          }
        }
        step(tr('scheduleImport.preenchendoOsDadosNLength', { n: i + 1, length: tasks.length }))
      }
      finished.value = true
      return true
    } catch (e) {
      error.value = e instanceof Error ? e.message : tl('Não foi possível concluir a importação.')
      return false
    } finally {
      running.value = false
    }
  }

  return { running, done, total, stage, warnings, error, finished, run, cancel, reset }
}
