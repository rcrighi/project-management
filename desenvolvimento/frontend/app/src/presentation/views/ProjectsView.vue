<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import type { Project, ProjectGroup, ProjectInput, ProjectStatus } from '@/domain/projects/Project'
import type { ProjectTemplate, SaveTemplateInput } from '@/domain/templates/Template'
import { PROJECT_STATUS_LABELS, PROJECT_TYPE_LABELS } from '@/domain/projects/Project'
import { projectsToCsv } from '@/domain/projects/ProjectRules'
import { container } from '@/infrastructure/di/container'
import AppPanel from '../components/AppPanel.vue'
import ConfirmDialog from '../components/ConfirmDialog.vue'
import DuplicateDialog from '../components/DuplicateDialog.vue'
import FilterBar from '../components/FilterBar.vue'
import GroupModal from '../components/GroupModal.vue'
import GroupTreeItem from '../components/GroupTreeItem.vue'
import NewProjectPanel from '../components/NewProjectPanel.vue'
import SaveTemplateDialog from '../components/SaveTemplateDialog.vue'
import PaginationFooter from '../components/PaginationFooter.vue'
import ProjectMenu from '../components/ProjectMenu.vue'
import ProjectModal from '../components/ProjectModal.vue'
import { useProjects } from '../composables/useProjects'
import { useTemplates } from '../composables/useTemplates'
import AppShell from '../layouts/AppShell.vue'
const { tr, tl } = useI18n()

const p = useProjects(container)
const tpl = useTemplates(container)
const router = useRouter()

const MIN_ROWS = 8
const initials = (name: string) => name.split(/\s+/).filter(Boolean).slice(0, 2).map((w) => w[0]!.toUpperCase()).join('')
const statusCount = computed(() => {
  const c: Record<ProjectStatus, number> = { Planned: 0, InProgress: 0, Completed: 0, OnHold: 0 }
  for (const r of rows.value) c[r.status]++
  return c
})
const statusClass: Record<ProjectStatus, string> = { Planned: 'chip--wait', InProgress: 'chip--run', Completed: 'chip--ok', OnHold: 'chip--cancel' }

const panelRef = ref<HTMLElement>()
const fullscreen = ref(false)
const groupsCollapsed = ref(false)
const searchText = ref('')

// Busca com atraso para não consultar a API a cada tecla.
let timer: ReturnType<typeof setTimeout> | undefined
watch(searchText, (value) => {
  clearTimeout(timer)
  timer = setTimeout(() => p.setSearch(value), 300)
})
onBeforeUnmount(() => clearTimeout(timer))

const rows = computed(() => p.result.value.items)
const showEmpty = computed(() => !rows.value.length && !p.loading.value)
const fillers = computed(() => Math.max(0, MIN_ROWS - rows.value.length))
const offset = computed(() => (p.page.value - 1) * p.pageSize.value)
const selectedGroupName = computed(() => p.groups.value.find((g) => g.id === p.groupId.value)?.name ?? tl('Todos os Projetos'))

// Modais
const projectModal = ref(false)
const editing = ref<Project | null>(null)
const groupModal = ref(false)
const groupParent = ref<string | null>(null)
const deleting = ref<Project | null>(null)
const deletingGroup = ref<ProjectGroup | null>(null)
const duplicating = ref<Project | null>(null)
const modalError = ref('')
const busy = ref(false)

// Novo projeto: primeiro o painel de escolha (em branco ou modelo), depois o formulário.
const newPanel = ref(false)
const pickedTemplate = ref<ProjectTemplate | null>(null)
const savingTemplate = ref<Project | null>(null)
const deletingTemplate = ref<ProjectTemplate | null>(null)

const openNew = () => { modalError.value = ''; newPanel.value = true; void tpl.load() }
const chooseTemplate = (template: ProjectTemplate | null) => {
  newPanel.value = false
  editing.value = null
  pickedTemplate.value = template
  modalError.value = ''
  projectModal.value = true
}
const openEdit = (project: Project) => { editing.value = project; pickedTemplate.value = null; modalError.value = ''; projectModal.value = true }
const openGroup = (parent: string | null) => { groupParent.value = parent; modalError.value = ''; groupModal.value = true }

async function guarded(action: () => Promise<boolean>) {
  busy.value = true
  modalError.value = ''
  const ok = await action()
  busy.value = false
  if (!ok) modalError.value = p.error.value
  return ok
}

async function saveProject(input: ProjectInput, startDate?: string) {
  const template = pickedTemplate.value
  if (template && !editing.value && startDate) {
    busy.value = true
    modalError.value = ''
    const created = await tpl.createProject(template, { project: input, startDate })
    busy.value = false
    if (!created) { modalError.value = tpl.error.value; return }
    projectModal.value = false
    p.error.value = ''
    p.notice.value = tr('projects.oProjetoNameFoiCriado', { name: created.name, name2: template.name })
    await p.load()
    return
  }
  if (await guarded(() => p.saveProject(editing.value?.id ?? null, input))) projectModal.value = false
}

const openSaveTemplate = (project: Project) => { tpl.error.value = ''; savingTemplate.value = project }
async function confirmSaveTemplate(input: SaveTemplateInput) {
  const source = savingTemplate.value
  if (!source) return
  busy.value = true
  const ok = await tpl.saveFromProject(source, input)
  busy.value = false
  if (!ok) return
  savingTemplate.value = null
  p.error.value = ''
  p.notice.value = tr('projects.oModeloNFoiSalvo', { n: input.name.trim() })
}
async function confirmDeleteTemplate() {
  const target = deletingTemplate.value
  if (!target) return
  busy.value = true
  await tpl.remove(target)
  busy.value = false
  deletingTemplate.value = null
}
async function saveGroup(name: string, parentId: string | null) {
  if (await guarded(() => p.createGroup(name, parentId))) groupModal.value = false
}
async function confirmDeleteGroup() {
  const target = deletingGroup.value
  if (!target) return
  await guarded(() => p.deleteGroup(target))
  deletingGroup.value = null // o motivo da recusa (grupo não vazio) aparece no aviso da página
}
const askDeleteGroup = (id: string) => { p.error.value = ''; p.notice.value = ''; deletingGroup.value = p.groups.value.find((g) => g.id === id) ?? null }

const openDuplicate = (project: Project) => { modalError.value = ''; duplicating.value = project }
async function confirmDuplicate(payload: { name: string | null; shiftDays: number }) {
  const source = duplicating.value
  if (source && (await guarded(() => p.duplicateProject(source, payload.name, payload.shiftDays)))) duplicating.value = null
}

async function confirmDelete() {
  const target = deleting.value
  if (target && (await guarded(() => p.deleteProject(target)))) deleting.value = null
}

// Arrastar projeto para um grupo
const dragging = ref<Project | null>(null)
const rootDrop = ref(false)
const onDragStart = (e: DragEvent, project: Project) => {
  dragging.value = project
  e.dataTransfer?.setData('text/plain', project.id)
  if (e.dataTransfer) e.dataTransfer.effectAllowed = 'move'
}
async function dropOn(groupId: string | null) {
  rootDrop.value = false
  const project = dragging.value
  dragging.value = null
  if (project && project.groupId !== groupId) await p.moveProject(project, groupId)
}

function exportCsv() {
  const blob = new Blob(['﻿' + projectsToCsv(rows.value)], { type: 'text/csv;charset=utf-8' })
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = 'projetos.csv'
  a.click()
  URL.revokeObjectURL(url)
}

async function toggleFullscreen() {
  if (document.fullscreenElement) await document.exitFullscreen()
  else await panelRef.value?.requestFullscreen?.()
}
const onFullscreenChange = () => { fullscreen.value = !!document.fullscreenElement }

onMounted(async () => {
  document.addEventListener('fullscreenchange', onFullscreenChange)
  await Promise.all([p.loadGroups(), p.load()])
})
onBeforeUnmount(() => document.removeEventListener('fullscreenchange', onFullscreenChange))
</script>

<template>
  <AppShell active-nav="projetos">
    <div ref="panelRef" class="proj-fs">
      <AppPanel :title="tr('projects.cadastroDeProjetos')">
        <template #icon>
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M10 10.5 8 13l2 2.5" /><path d="m14 10.5 2 2.5-2 2.5" /><path d="M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z" /></svg>
        </template>
        <template #actions>
          <div class="toolbar-actions">
            <button type="button" class="toolbar-icon-btn" :title="tr('projects.exportarCsvPaginaAtual')" data-test="export-csv" :disabled="!rows.length" @click="exportCsv">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="16" rx="2" /><path d="M3 10h18" /><path d="M9 4v16" /></svg>
            </button>
            <button type="button" class="toolbar-icon-btn" :class="{ 'is-active': fullscreen }" :title="fullscreen ? tl('Sair da tela cheia') : tl('Tela cheia')" data-test="fullscreen" @click="toggleFullscreen">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 9V5a1 1 0 0 1 1-1h4" /><path d="M20 9V5a1 1 0 0 0-1-1h-4" /><path d="M4 15v4a1 1 0 0 0 1 1h4" /><path d="M20 15v4a1 1 0 0 1-1 1h-4" /></svg>
            </button>
          </div>
        </template>

        <div class="auto-layout">
          <div class="auto-groups-wrap" :class="{ 'is-collapsed': groupsCollapsed }" data-test="groups-wrap">
            <aside class="auto-groups">
              <div class="auto-groups-header">
                <span class="auto-groups-title">{{ tr('projects.grupos') }}</span>
                <button type="button" class="auto-groups-add" :title="tr('projects.novoGrupo')" data-test="add-group" @click="openGroup(null)">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14" /><path d="M5 12h14" /></svg>
                </button>
              </div>
              <nav class="auto-groups-tree">
                <button
                  type="button" class="auto-groups-root" :class="{ 'is-active': !p.groupId.value, 'is-drop-target': rootDrop }" data-test="group-root"
                  @click="p.selectGroup(null)" @dragover.prevent="rootDrop = true" @dragleave="rootDrop = false" @drop.prevent="dropOn(null)"
                >
                  <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M10 10.5 8 13l2 2.5" /><path d="m14 10.5 2 2.5-2 2.5" /><path d="M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z" /></svg>
                  {{ tr('projects.todosOsProjetos') }}
                </button>
                <GroupTreeItem v-for="g in p.tree.value" :key="g.id" :node="g" :selected-id="p.groupId.value" @select="p.selectGroup" @add-subgroup="openGroup" @drop-project="dropOn" @delete-group="askDeleteGroup" />
              </nav>
            </aside>
          </div>
          <button type="button" class="auto-groups-toggle" :title="groupsCollapsed ? tl('Expandir painel de grupos') : tl('Recolher painel de grupos')" data-test="groups-toggle" @click="groupsCollapsed = !groupsCollapsed">
            <svg width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" class="auto-groups-toggle-arrow" :class="{ 'is-flipped': groupsCollapsed }"><path d="M15 18l-6-6 6-6" /></svg>
          </button>

          <section class="auto-detail">
            <FilterBar v-model="searchText" :placeholder="tr('projects.buscarPorNomeOuVersao')">
              <button type="button" class="app-btn app-btn--primary" data-test="add-project" @click="openNew">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14" /><path d="M5 12h14" /></svg>
                {{ tr('projects.adicionarProjeto') }}
              </button>
            </FilterBar>

            <span class="auto-detail-title" data-test="group-title">{{ selectedGroupName }}</span>
            <div v-if="rows.length" class="proj-stats" data-test="stats">
              <span v-for="(label, key) in PROJECT_STATUS_LABELS" :key="key" class="stat" :class="statusClass[key]"><b>{{ statusCount[key] }}</b>{{ label }}</span>
            </div>
            <p v-if="p.error.value && !projectModal && !groupModal" class="proj-msg proj-msg--erro" role="alert" data-test="error">{{ p.error.value }}</p>
            <p v-if="p.notice.value" class="proj-msg proj-msg--ok" role="status" data-test="notice">{{ p.notice.value }}</p>

            <div class="table-scroll">
            <table class="app-data-table" data-test="projects-table">
              <thead>
                <tr><th class="col-index">#</th><th>{{ tr('common.nome') }}</th><th>{{ tr('projects.grupo') }}</th><th>{{ tr('common.tipo') }}</th><th>{{ tr('projects.versao') }}</th><th>{{ tr('common.situacao') }}</th><th class="col-actions" /></tr>
              </thead>
              <tbody>
                <tr v-for="(row, i) in rows" :key="row.id" class="data-row" draggable="true" data-test="project-row" @dragstart="onDragStart($event, row)" @dragend="dragging = null">
                  <td class="col-index">{{ offset + i + 1 }}</td>
                  <td class="cell-name"><span class="pavatar" :class="`pt--${row.type}`" aria-hidden="true">{{ initials(row.name) }}</span><span class="pname-text">{{ row.name }}</span></td>
                  <td>{{ row.groupName ?? '—' }}</td>
                  <td><span class="tipo-badge" :class="`pt--${row.type}`">{{ PROJECT_TYPE_LABELS[row.type] }}</span></td>
                  <td>{{ row.version || '—' }}</td>
                  <td><span class="chip" :class="statusClass[row.status]">{{ PROJECT_STATUS_LABELS[row.status] }}</span></td>
                  <td class="col-actions">
                    <span class="row-actions">
                      <button type="button" class="row-action-btn row-action-btn--edit" :title="tr('common.editar')" data-test="edit-project" @click="openEdit(row)">
                        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z" /></svg>
                      </button>
                      <button type="button" class="row-action-btn row-action-btn--edit" :title="tr('common.duplicar')" data-test="duplicate-project" @click="openDuplicate(row)">
                        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="9" y="9" width="12" height="12" rx="2" /><path d="M5 15H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h10a1 1 0 0 1 1 1v1" /></svg>
                      </button>
                      <button type="button" class="row-action-btn row-action-btn--edit" :title="tr('projects.salvarComoModelo')" data-test="save-template" @click="openSaveTemplate(row)">
                        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="3" width="18" height="18" rx="3" /><path d="M3 9h18" /><path d="M9 21V9" /></svg>
                      </button>
                      <ProjectMenu :name="row.name" @go="(view) => router.push(`/projetos/${row.id}/${view}`)" />
                      <button type="button" class="row-action-btn row-action-btn--delete" :title="tr('common.excluir')" data-test="delete-project" @click="deleting = row">
                        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /><path d="M10 11v6" /><path d="M14 11v6" /></svg>
                      </button>
                    </span>
                  </td>
                </tr>
                <tr v-for="n in fillers" :key="`f${n}`" class="data-row empty-row" :aria-hidden="!(n === 1 && showEmpty)">
                  <td v-if="n === 1 && showEmpty" colspan="7" class="proj-empty" data-test="empty">{{ tr('projects.nenhumProjetoEncontrado') }}</td>
                  <td v-else colspan="7">{{ tr('projects.nbsp') }}</td>
                </tr>
              </tbody>
            </table>
            </div>
            <p class="auto-drag-hint">{{ tr('projects.arrasteUmProjetoDaLista') }}</p>

            <PaginationFooter :total="p.result.value.total" :page="p.page.value" :page-size="p.pageSize.value" @update:page="p.goToPage" @update:page-size="p.setPageSize" />
          </section>
        </div>
      </AppPanel>
    </div>

    <NewProjectPanel :open="newPanel" :templates="tpl.templates.value" :loading="tpl.loading.value" :error="tpl.error.value" @close="newPanel = false" @choose="chooseTemplate" @delete="(t) => { tpl.error.value = ''; deletingTemplate = t }" />
    <ProjectModal :open="projectModal" :project="editing" :template="pickedTemplate" :groups="p.groups.value" :default-group-id="p.groupId.value" :error="modalError" :saving="busy" @close="projectModal = false" @save="saveProject" />
    <SaveTemplateDialog :open="savingTemplate !== null" :project-name="savingTemplate?.name ?? ''" :error="tpl.error.value" :busy="busy" @cancel="savingTemplate = null" @confirm="confirmSaveTemplate" />
    <ConfirmDialog :open="deletingTemplate !== null" :message="tr('projects.excluirOModeloQuotName', { name: deletingTemplate?.name })" detail="Os projetos já criados a partir dele não são afetados." :busy="busy" @cancel="deletingTemplate = null" @confirm="confirmDeleteTemplate" />
    <GroupModal :open="groupModal" :groups="p.groups.value" :parent-id="groupParent" :error="modalError" :saving="busy" @close="groupModal = false" @save="saveGroup" />
    <DuplicateDialog
      :open="duplicating !== null" :title="tr('projects.duplicarProjeto')" :default-name="duplicating ? tr('projects.nameCopia', { name: duplicating.name }) : ''"
      description="Copia o cadastro, os repositórios, os recursos, as colunas do board e o cronograma com seus vínculos. O andamento começa zerado; custos lançados, impactos e comentários não são copiados."
      :error="modalError" :busy="busy" @cancel="duplicating = null" @confirm="confirmDuplicate"
    />
    <ConfirmDialog :open="deletingGroup !== null" :message="tr('projects.excluirOGrupoQuotName', { name: deletingGroup?.name })" detail="Só é possível excluir grupos vazios: sem projetos e sem subgrupos." :busy="busy" @cancel="deletingGroup = null" @confirm="confirmDeleteGroup" />
    <ConfirmDialog :open="deleting !== null" :message="tr('projects.excluirOProjetoQuotName', { name: deleting?.name })" detail="Esta ação não pode ser desfeita." :busy="busy" @cancel="deleting = null" @confirm="confirmDelete" />
  </AppShell>
</template>

<style scoped>
.proj-fs { width: 100%; background-color: var(--c-canvas); }
.proj-fs:fullscreen { max-width: none; padding: 1.5rem; overflow: auto; }
.toolbar-actions { display: flex; align-items: center; gap: 0.75rem; }
.toolbar-icon-btn { display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: var(--c-primary); cursor: pointer; background: none; border: none; border-radius: var(--radius-xs); transition: background-color var(--dur-1) var(--ease); }
.toolbar-icon-btn:hover:not(:disabled) { background-color: var(--c-primary-50); }
.toolbar-icon-btn:focus-visible { outline: none; box-shadow: var(--ring); }
.toolbar-icon-btn:disabled { cursor: not-allowed; opacity: 0.4; }
.toolbar-icon-btn.is-active { color: var(--c-primary-600); background-color: var(--c-primary-50); }

.auto-layout { display: flex; min-height: calc(var(--view-h, 100vh) - 4rem - 2px); margin: -1.5rem; }
.auto-groups-wrap { display: flex; flex: none; width: 16rem; overflow: hidden; transition: width 0.18s; }
.auto-groups-wrap.is-collapsed { width: 0; }
.auto-groups { display: flex; flex: none; flex-direction: column; width: 16rem; box-sizing: border-box; padding: 1rem 0.75rem; overflow-y: auto; background-color: #faf9f8; border-right: 1px solid #e9e8e7; }
.auto-groups-header { display: flex; align-items: center; justify-content: space-between; margin-bottom: 0.5rem; padding: 0 0.3rem; }
.auto-groups-title { font-size: 0.72rem; font-weight: 700; letter-spacing: 0.03em; text-transform: uppercase; color: #a3a09d; }
.auto-groups-add { display: inline-flex; align-items: center; justify-content: center; width: 1.5rem; height: 1.5rem; color: var(--c-primary); cursor: pointer; background: none; border: 1px solid #d3bfd7; border-radius: 0.35rem; transition: background-color 0.15s, border-color 0.15s; }
.auto-groups-add:hover { background-color: #f5eff6; border-color: #6e3f75; }
.auto-groups-tree { display: flex; flex-direction: column; gap: 0.1rem; }
.auto-groups-root { display: flex; align-items: center; gap: 0.5rem; width: 100%; margin-bottom: 0.35rem; padding: 0.5rem 0.4rem; font: inherit; font-size: 0.85rem; font-weight: 700; text-align: left; color: #333; cursor: pointer; background: none; border: none; border-radius: 0.4rem; }
.auto-groups-root:hover { background-color: #f5eff6; }
.auto-groups-root.is-active { color: var(--c-primary); background-color: #f5eff6; }
.auto-groups-root.is-drop-target { color: var(--c-primary); background-color: var(--t-primary-bg); outline: 2px dashed #6e3f75; outline-offset: -2px; }
.auto-groups-toggle { display: flex; flex: none; align-items: center; justify-content: center; width: 0.9rem; color: #fff; cursor: pointer; background-color: #6e3f75; border: none; border-right: 1px solid #4f2a56; transition: background-color 0.15s; }
.auto-groups-toggle:hover { background-color: #4f2a56; }
.auto-groups-toggle-arrow { flex: none; transition: transform 0.18s; }
.auto-groups-toggle-arrow.is-flipped { transform: rotate(180deg); }
.auto-detail { display: flex; flex: auto; flex-direction: column; min-width: 0; padding: 1.5rem; overflow-y: auto; }
.auto-detail-title { display: block; margin: -0.5rem 0 1rem; font-size: 0.78rem; font-weight: 700; letter-spacing: 0.03em; text-transform: uppercase; color: #a3a09d; }
.auto-drag-hint { margin: 0.5rem 0 0; font-size: 0.78rem; color: #a3a09d; }
.proj-msg { margin: 0 0 0.75rem; padding: 0.55rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; border-radius: var(--radius-sm); }
.proj-msg--erro { color: var(--c-danger); background-color: var(--c-danger-bg); border: 1px solid var(--c-danger-border); }
.proj-msg--ok { color: var(--c-success); background-color: var(--c-success-bg); }
.app-data-table td.proj-empty { font-size: var(--fs-sm); text-align: center; color: var(--c-text-faint); }

.app-data-table { width: 100%; border-collapse: collapse; font-variant-numeric: tabular-nums; }
.app-data-table thead th { padding: 0.7rem 0.9rem; font-size: var(--fs-sm); font-weight: 700; text-align: left; white-space: nowrap; color: var(--c-primary); border-bottom: 1px solid var(--c-border); }
.app-data-table td { height: 3rem; padding: 0 0.9rem; font-size: var(--fs-sm); vertical-align: middle; color: var(--c-text); border-bottom: 1px solid var(--c-border); }
.data-row:nth-child(odd) { background-color: var(--c-surface-2); }
.data-row[draggable='true'] { cursor: grab; }
.data-row[draggable='true']:active { cursor: grabbing; }
.data-row:hover:not(.empty-row) { background-color: var(--c-primary-50); }
.empty-row td { border-bottom-color: transparent; }
.col-index { width: 3rem; color: var(--c-text-faint); }
.cell-name { font-weight: 600; color: var(--c-ink); }
.col-actions { width: 8.5rem; text-align: right; }
.tipo-badge { display: inline-flex; align-items: center; padding: 0.2rem 0.6rem; font-size: 0.72rem; font-weight: 700; letter-spacing: 0.02em; text-transform: uppercase; color: var(--c-primary); background-color: #f5eff6; border-radius: 999px; }
.chip { display: inline-flex; align-items: center; padding: 0.2rem 0.6rem; font-size: var(--fs-xs); font-weight: 700; white-space: nowrap; border-radius: var(--radius-pill); }
.chip--ok { color: var(--c-success); background-color: var(--c-success-bg); }
.chip--run { color: var(--c-primary-600); background-color: var(--c-primary-50); }
.chip--wait { color: var(--t-warn-fg); background-color: var(--t-warn-bg); }
.chip--cancel { color: var(--c-text-muted); background-color: var(--c-surface-3); }
.row-actions { display: flex; justify-content: flex-end; gap: 0.5rem; }
.row-action-btn { display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; cursor: pointer; background-color: transparent; border: 1px solid transparent; border-radius: var(--radius-xs); transition: background-color var(--dur-1) var(--ease), border-color var(--dur-1) var(--ease), color var(--dur-1) var(--ease); }
.row-action-btn:focus-visible { outline: none; box-shadow: var(--ring); }
.row-action-btn--edit { color: var(--c-primary); border-color: var(--c-primary-200); }
.row-action-btn--edit:hover { color: var(--c-primary-600); background-color: var(--c-primary-50); border-color: var(--c-primary-600); }
.row-action-btn--tool { color: var(--c-text-muted); border-color: var(--c-border-strong); }
.row-action-btn--tool:hover { color: var(--c-ink); background-color: var(--c-surface-3); border-color: var(--c-text-muted); }
.row-action-btn--delete { color: var(--c-danger-solid); border-color: var(--c-danger-border); }
.row-action-btn--delete:hover { color: var(--c-danger); background-color: var(--c-danger-bg); border-color: var(--c-danger); }

/* ---- Visual moderno ---- */
.proj-fs :deep(.app-panel) { border-radius: var(--radius-lg); box-shadow: var(--shadow-md); }
.proj-fs :deep(.app-panel-header) { height: 4rem; background: linear-gradient(135deg, #5a2f66, #43234a 70%); border-bottom: 0; }
.proj-fs :deep(.app-panel-title) { color: #fff; }
.proj-fs :deep(.app-panel-icon) { color: #fff; background: #ffffff26; box-shadow: 0 0 0 5px #ffffff12; }
.toolbar-icon-btn { color: #fff; border-radius: var(--radius-md); background: #ffffff1a; }
.toolbar-icon-btn:hover:not(:disabled), .toolbar-icon-btn.is-active { color: #fff; background-color: #ffffff38; }

.auto-groups { background: linear-gradient(180deg, var(--c-surface-2), var(--c-surface-3)); border-right: 1px solid var(--c-border); }
.auto-groups-title { color: var(--c-primary); letter-spacing: 0.08em; }
.auto-groups-add { border-radius: 50%; color: #fff; background: linear-gradient(135deg, #8a52a3, #6e3f75); border: 0; box-shadow: 0 4px 10px -3px #6e3f7599; }
.auto-groups-add:hover { background: linear-gradient(135deg, #9a62b3, #7e4f85); transform: scale(1.08); }
.auto-groups-root { border-radius: var(--radius-md); transition: all var(--dur-1) var(--ease); }
.auto-groups-root.is-active { color: #fff; background: linear-gradient(135deg, #8a52a3, #6e3f75); box-shadow: 0 8px 16px -8px #6e3f75b0; }
.auto-groups-toggle { width: 1rem; background: linear-gradient(180deg, #8a52a3, #5a2f66); border-right: 0; }

.auto-detail { background: var(--c-canvas); }
.auto-detail-title { margin: 0 0 0.75rem; font-size: 1.1rem; letter-spacing: -0.01em; text-transform: none; color: var(--c-ink); }
.proj-stats { display: flex; flex-wrap: wrap; gap: 0.5rem; margin-bottom: 1rem; }
.stat { display: inline-flex; align-items: center; gap: 0.45rem; padding: 0.3rem 0.8rem; font-size: var(--fs-xs); font-weight: 600; border-radius: var(--radius-pill); }
.stat b { font-size: var(--fs-sm); font-weight: 800; }
.stat::before { content: ''; width: 0.5rem; height: 0.5rem; background: currentColor; border-radius: 50%; order: -1; }

.app-data-table { border-collapse: separate; border-spacing: 0 0.45rem; }
.app-data-table thead th { padding: 0.3rem 0.9rem; font-size: var(--fs-xs); letter-spacing: 0.08em; text-transform: uppercase; color: var(--c-text-faint); border-bottom: 0; }
.app-data-table td { background: var(--c-surface); border-bottom: 0; border-top: 1px solid var(--c-border); border-bottom: 1px solid var(--c-border); transition: background-color var(--dur-1) var(--ease); }
.app-data-table td:first-child { border-left: 1px solid var(--c-border); border-radius: var(--radius-md) 0 0 var(--radius-md); }
.app-data-table td:last-child { border-right: 1px solid var(--c-border); border-radius: 0 var(--radius-md) var(--radius-md) 0; }
.data-row:nth-child(odd) { background-color: transparent; }
.data-row { transition: transform var(--dur-2) var(--ease), filter var(--dur-2) var(--ease); }
.data-row:hover:not(.empty-row) { background-color: transparent; transform: translateY(-2px); filter: drop-shadow(0 8px 12px #6e3f751f); }
.data-row:hover:not(.empty-row) td { background: var(--c-surface); border-color: var(--c-primary-200); }
.empty-row td { background: transparent; border-color: transparent; }
.cell-name { display: table-cell; }
.cell-name > * { vertical-align: middle; }
.pavatar { display: inline-flex; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; margin-right: 0.75rem; font-size: var(--fs-xs); font-weight: 800; color: #fff; background: linear-gradient(135deg, var(--pc-a, #8a52a3), var(--pc-b, #6e3f75)); border-radius: 10px; box-shadow: 0 6px 12px -6px var(--pc-b, #6e3f75); }
.pt--Web { --pc-a: #8a52a3; --pc-b: #6e3f75; }
.pt--Api { --pc-a: #3aa57a; --pc-b: #2e7d5c; }
.pt--Mobile { --pc-a: #e8845f; --pc-b: #c65d3b; }
.pt--Desktop { --pc-a: #5b7fd1; --pc-b: #3f5fae; }
.pt--Integration { --pc-a: #f0a13a; --pc-b: #c9810f; }
.pt--Other { --pc-a: #9a9189; --pc-b: #6f6962; }
.tipo-badge { color: var(--pc-b); background: color-mix(in srgb, var(--pc-b) 12%, transparent); }
.chip { gap: 0.4rem; }
.chip::before { content: ''; width: 0.45rem; height: 0.45rem; background: currentColor; border-radius: 50%; }
.stat.chip--ok, .stat.chip--run, .stat.chip--wait, .stat.chip--cancel { background-color: color-mix(in srgb, currentColor 11%, transparent); }
.chip--run::before { animation: proj-pulse 1.8s ease-out infinite; }
@keyframes proj-pulse { 0% { box-shadow: 0 0 0 0 currentColor; } 70%, 100% { box-shadow: 0 0 0 6px transparent; } }
.row-action-btn { border-radius: var(--radius-md); background: var(--c-surface); }
.row-action-btn:hover { transform: translateY(-1px); }
.auto-drag-hint { margin-top: 0.25rem; }
@media (prefers-reduced-motion: reduce) { .chip--run::before, .data-row { animation: none; transition: none; } }

/* ---- Responsivo ---- */
.table-scroll { min-width: 0; overflow-x: auto; -webkit-overflow-scrolling: touch; }
.app-data-table { min-width: 46rem; }
.auto-detail { padding: clamp(0.75rem, 2vw, 1.5rem); }
@media (max-width: 900px) {
  .auto-layout { flex-direction: column; margin: -1rem; }
  .auto-groups-wrap, .auto-groups-wrap.is-collapsed { width: 100%; max-height: 13rem; }
  .auto-groups { width: 100%; border-right: 0; border-bottom: 1px solid var(--c-border); }
  .auto-groups-toggle { display: none; }
  .proj-fs :deep(.app-panel-body) { padding: 1rem; }
}
@media (max-width: 560px) { .proj-fs :deep(.app-panel-title) { font-size: 1.1rem; } }
</style>
