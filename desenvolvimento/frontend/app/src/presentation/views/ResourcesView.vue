<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { formatCurrency, joinResourceNames, splitResourceNames, type Resource, type ResourceInput } from '@/domain/resources/Resource'
import { analyzeLeveling, keyOf, reassignNames, type Suggestion } from '@/domain/resources/ResourceLeveling'
import { container } from '@/infrastructure/di/container'
import AppPanel from '../components/AppPanel.vue'
import ConfirmDialog from '../components/ConfirmDialog.vue'
import ResourceCalendars from '../components/ResourceCalendars.vue'
import ResourceLevelingDialog from '../components/ResourceLevelingDialog.vue'
import ResourceModal from '../components/ResourceModal.vue'
import { useResources } from '../composables/useResources'
import { useSchedule } from '../composables/useSchedule'
import AppShell from '../layouts/AppShell.vue'
const { tr, tl } = useI18n()

const route = useRoute()
const router = useRouter()
const projectId = String(route.params.id)
const r = useResources(container, projectId)
const sched = useSchedule(container, projectId)
const leveling = ref(false)
const modal = ref(false)
const editing = ref<Resource | null>(null)
const deleting = ref<Resource | null>(null)
const modalError = ref('')
const search = ref('')
/** Abas: cadastro de recursos ou calendários (base e individuais). */
const tab = ref<'recursos' | 'calendarios'>(route.query.aba === 'calendarios' ? 'calendarios' : 'recursos')
const setTab = (t: 'recursos' | 'calendarios') => { tab.value = t; router.replace({ query: t === 'recursos' ? {} : { aba: t } }) }

const rows = computed(() => {
  const q = search.value.trim().toLowerCase()
  return q ? r.resources.value.filter((x) => `${x.name} ${x.role}`.toLowerCase().includes(q)) : r.resources.value
})
const average = computed(() => (r.resources.value.length ? r.resources.value.reduce((s, x) => s + x.hourlyRate, 0) / r.resources.value.length : 0))

const report = computed(() => analyzeLeveling(sched.tasks.value, r.resources.value))

/** Aplica as trocas no cronograma, uma a uma; para na primeira que falhar. */
async function applyLeveling(list: Suggestion[]) {
  for (const sg of list) {
    const task = sched.tasks.value.find((t) => t.id === sg.taskId)
    if (!task) continue
    const names = reassignNames(splitResourceNames(task.resourceNames), sg.fromKey, sg.to)
    if (names.some((n) => keyOf(n) === sg.fromKey)) continue
    if (!(await sched.updateTask(task, { resourceNames: joinResourceNames(names) }))) return
  }
}

const openNew = () => { editing.value = null; modalError.value = ''; modal.value = true }
const openEdit = (res: Resource) => { editing.value = res; modalError.value = ''; modal.value = true }

async function save(input: ResourceInput) {
  modalError.value = ''
  if (await r.save(editing.value?.id ?? null, input)) modal.value = false
  else modalError.value = r.error.value
}

async function confirmDelete() {
  if (deleting.value) await r.remove(deleting.value.id)
  deleting.value = null
}

onMounted(() => { r.load(); sched.load() })
</script>

<template>
  <AppShell active-nav="projetos">
    <AppPanel :title="tr('resources.recursosDoProjeto')">
      <template #icon>
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 2 2 7l10 5 10-5-10-5z" /><path d="m2 17 10 5 10-5" /><path d="m2 12 10 5 10-5" /></svg>
      </template>
      <template #actions>
        <button type="button" class="app-btn app-btn--outline" data-test="back-schedule" @click="router.push(`/projetos/${projectId}/cronograma`)">{{ tr('common.cronograma') }}</button>
        <button v-if="tab === 'recursos'" type="button" class="app-btn app-btn--outline lv-open" data-test="open-leveling" @click="leveling = true">
          {{ tr('resources.nivelamentoDeRecursos') }}
          <span v-if="report.overloaded.length" class="lv-count" data-test="leveling-count" :title="tr('resources.lengthPessoaSAcimaDa', { length: report.overloaded.length })">{{ report.overloaded.length }}</span>
        </button>
        <button v-if="tab === 'recursos'" type="button" class="app-btn app-btn--primary" data-test="add-resource" @click="openNew">{{ tr('resources.novoRecurso') }}</button>
      </template>

      <div class="res-tabs" role="tablist">
        <button type="button" role="tab" class="res-tab" :class="{ 'is-on': tab === 'recursos' }" :aria-selected="tab === 'recursos'" data-test="tab-resources" @click="setTab('recursos')">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M9 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7z" /><path d="M2.5 20a6.5 6.5 0 0 1 13 0" /><path d="M16 4.3a3.5 3.5 0 0 1 0 6.4" /><path d="M18 14.2a6.5 6.5 0 0 1 3.5 5.8" /></svg>
          {{ tr('common.recursos') }}
        </button>
        <button type="button" role="tab" class="res-tab" :class="{ 'is-on': tab === 'calendarios' }" :aria-selected="tab === 'calendarios'" data-test="tab-calendars" @click="setTab('calendarios')">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="17" rx="2" /><path d="M16 2v4M8 2v4M3 10h18" /></svg>
          {{ tr('resources.calendarios') }}
        </button>
      </div>

      <ResourceCalendars v-if="tab === 'calendarios'" :project-id="projectId" :resources="r.resources.value" :tasks="sched.tasks.value" />

      <template v-else>
      <div class="res-top">
        <input v-model="search" class="app-field-input res-search" type="search" :placeholder="tr('resources.buscarPorNomeOuFuncao')" data-test="resource-search" />
        <div v-if="r.resources.value.length" class="res-stats" data-test="resource-stats">
          <span class="stat"><b>{{ r.resources.value.length }}</b>{{ tr('resources.recursos') }}</span>
          <span class="stat"><b>{{ formatCurrency(average) }}</b>{{ tr('resources.valorMedioHora') }}</span>
        </div>
      </div>

      <p v-if="r.error.value && !modal" class="res-msg" role="alert" data-test="error">{{ r.error.value }}</p>
      <p v-if="r.loading.value" class="res-empty" data-test="loading">{{ tr('resources.carregandoRecursos') }}</p>

      <div v-else class="table-scroll">
        <table class="app-data-table" data-test="resources-table">
          <thead>
            <tr><th>{{ tr('common.nome') }}</th><th>{{ tr('resources.funcao') }}</th><th class="col-rate">{{ tr('resources.valorHora') }}</th><th class="col-rate">{{ tr('resources.custoDia8H') }}</th><th class="col-actions" /></tr>
          </thead>
          <tbody>
            <tr v-for="row in rows" :key="row.id" class="data-row" data-test="resource-row">
              <td class="cell-name">{{ row.name }}</td>
              <td>{{ row.role || '—' }}</td>
              <td class="col-rate" data-test="resource-rate-cell">{{ formatCurrency(row.hourlyRate) }}</td>
              <td class="col-rate">{{ formatCurrency(row.hourlyRate * 8) }}</td>
              <td class="col-actions">
                <span class="row-actions">
                  <button type="button" class="row-action-btn row-action-btn--edit" :title="tr('common.editar')" data-test="edit-resource" @click="openEdit(row)">
                    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z" /></svg>
                  </button>
                  <button type="button" class="row-action-btn row-action-btn--delete" :title="tr('common.excluir')" data-test="delete-resource" @click="deleting = row">
                    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg>
                  </button>
                </span>
              </td>
            </tr>
            <tr v-if="!rows.length"><td colspan="5" class="res-empty" data-test="empty">{{ r.resources.value.length ? tl('Nenhum recurso encontrado.') : tl('Nenhum recurso cadastrado.') }}</td></tr>
          </tbody>
        </table>
      </div>
      <p class="res-hint">{{ tr('resources.estesRecursosValemSomentePara') }}</p>
      </template>
    </AppPanel>

    <ResourceLevelingDialog :open="leveling" :report="report" :project-name="sched.schedule.value?.projectName ?? tl('Projeto')" :busy="sched.saving.value" :error="sched.error.value" @close="leveling = false" @apply="applyLeveling" />
    <ResourceModal :open="modal" :resource="editing" :error="modalError" :saving="r.saving.value" @close="modal = false" @save="save" />
    <ConfirmDialog :open="deleting !== null" :message="tr('resources.excluirORecursoQuotName', { name: deleting?.name })" detail="O recurso também será retirado das tarefas deste projeto." :busy="r.saving.value" @cancel="deleting = null" @confirm="confirmDelete" />
  </AppShell>
</template>

<style scoped>
.res-tabs { display: inline-flex; gap: 0.25rem; margin-bottom: 1.25rem; padding: 0.25rem; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.res-tab { display: inline-flex; align-items: center; gap: 0.5rem; padding: 0.45rem 1.2rem; font: inherit; font-size: 0.9rem; font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: transparent; border: none; border-radius: var(--radius-pill); transition: all var(--dur-2) var(--ease); }
.res-tab svg { width: 1rem; height: 1rem; }
.res-tab:hover { color: var(--c-primary); }
.res-tab:focus-visible { outline: none; box-shadow: var(--ring); }
.res-tab.is-on { color: var(--c-primary); background: var(--c-surface); box-shadow: var(--shadow-sm); }
.lv-open { display: inline-flex; align-items: center; gap: 0.5rem; }
.lv-count { display: inline-grid; place-items: center; min-width: 1.3rem; height: 1.3rem; padding: 0 0.35rem; font-size: 0.7rem; font-weight: 800; color: #fff; background: var(--c-danger-solid); border-radius: var(--radius-pill); }
.res-top { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.75rem; margin-bottom: 1rem; }
.res-search { max-width: 22rem; }
.res-stats { display: flex; gap: 0.5rem; }
.stat { padding: 0.3rem 0.85rem; font-size: var(--fs-sm); color: var(--c-text-muted); background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-pill); }
.stat b { margin-right: 0.35rem; color: var(--c-ink); }
.res-msg { margin: 0 0 0.75rem; padding: 0.55rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background-color: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-sm); }
.res-empty { padding: 1.5rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-faint); }
.res-hint { margin: 0.75rem 0 0; font-size: 0.78rem; color: var(--c-text-faint); }
.table-scroll { overflow-x: auto; }
.app-data-table { width: 100%; border-collapse: collapse; font-variant-numeric: tabular-nums; }
.app-data-table thead th { padding: 0.7rem 0.9rem; font-size: var(--fs-sm); font-weight: 700; text-align: left; white-space: nowrap; color: var(--c-primary); border-bottom: 1px solid var(--c-border); }
.app-data-table td { height: 3rem; padding: 0 0.9rem; font-size: var(--fs-sm); vertical-align: middle; color: var(--c-text); border-bottom: 1px solid var(--c-border); }
.data-row:nth-child(odd) { background-color: var(--c-surface-2); }
.data-row:hover { background-color: var(--c-primary-50); }
.cell-name { font-weight: 600; color: var(--c-ink); }
.col-rate { text-align: right !important; white-space: nowrap; }
.col-actions { width: 7rem; text-align: right; }
.row-actions { display: flex; justify-content: flex-end; gap: 0.5rem; }
.row-action-btn { display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; cursor: pointer; background-color: transparent; border: 1px solid transparent; border-radius: var(--radius-xs); }
.row-action-btn:focus-visible { outline: none; box-shadow: var(--ring); }
.row-action-btn--edit { color: var(--c-primary); border-color: var(--c-primary-200); }
.row-action-btn--edit:hover { color: var(--c-primary-600); background-color: var(--c-primary-50); border-color: var(--c-primary-600); }
.row-action-btn--delete { color: var(--c-danger-solid); border-color: var(--c-danger-border); }
.row-action-btn--delete:hover { color: var(--c-danger); background-color: var(--c-danger-bg); border-color: var(--c-danger); }
</style>
