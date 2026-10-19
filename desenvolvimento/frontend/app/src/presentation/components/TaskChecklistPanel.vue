<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, nextTick, ref } from 'vue'
import {
  CHECKLIST_STATUS_LABELS, MAX_CHECKLIST_TITLE, checklistProgress, elapsedLabel, stampLabel,
  type ChecklistInput, type ChecklistItem, type ChecklistStatus,
} from '@/domain/checklists/Checklist'
const { tr, tl } = useI18n()

/** Aba "Sub-tarefas": checklist da tarefa, mostrando o que foi iniciado, quando começou e quando terminou. */
const props = defineProps<{ items: ChecklistItem[]; loading?: boolean; saving?: boolean; error?: string }>()
const emit = defineEmits<{
  add: [input: ChecklistInput]
  update: [id: string, input: ChecklistInput]
  remove: [id: string]
}>()

type Filter = 'all' | ChecklistStatus
const filter = ref<Filter>('all')
const newTitle = ref('')
const editingId = ref<string | null>(null)
const editTitle = ref('')
const deletingId = ref<string | null>(null)
const newInput = ref<HTMLInputElement | null>(null)

const progress = computed(() => checklistProgress(props.items))
const visible = computed(() => (filter.value === 'all' ? props.items : props.items.filter((i) => i.status === filter.value)))
const filters = computed<{ key: Filter; label: string; count: number }[]>(() => [
  { key: 'all', label: tl('Todas'), count: progress.value.total },
  { key: 'Todo', label: CHECKLIST_STATUS_LABELS.Todo, count: progress.value.todo },
  { key: 'Doing', label: CHECKLIST_STATUS_LABELS.Doing, count: progress.value.doing },
  { key: 'Done', label: CHECKLIST_STATUS_LABELS.Done, count: progress.value.done },
])

const RING = 2 * Math.PI * 26
const dash = computed(() => `${(RING * progress.value.percent) / 100} ${RING}`)
const canAdd = computed(() => newTitle.value.trim().length > 0 && !props.saving)

function add() {
  if (!canAdd.value) return
  emit('add', { title: newTitle.value, status: 'Todo' })
  newTitle.value = ''
  void nextTick(() => newInput.value?.focus())
}

const setStatus = (item: ChecklistItem, status: ChecklistStatus) => emit('update', item.id, { title: item.title, status })
/** O círculo marca/desmarca como concluída (concluída volta para "a fazer"). */
const toggle = (item: ChecklistItem) => setStatus(item, item.status === 'Done' ? 'Todo' : 'Done')

async function startEdit(item: ChecklistItem) {
  deletingId.value = null
  editingId.value = item.id
  editTitle.value = item.title
  await nextTick()
  document.querySelector<HTMLInputElement>('[data-test="checklist-edit-input"]')?.select()
}
function saveEdit(item: ChecklistItem) {
  const title = editTitle.value.trim()
  editingId.value = null
  if (title && title !== item.title) emit('update', item.id, { title, status: item.status })
}
</script>

<template>
  <section class="cl" data-test="checklist-panel">
    <header class="cl-hero">
      <svg class="cl-ring" width="64" height="64" viewBox="0 0 64 64" role="img" :aria-label="tr('taskChecklistPanel.percentDasSubTarefasConcluidas', { percent: progress.percent })">
        <circle cx="32" cy="32" r="26" class="cl-ring-track" />
        <circle v-if="progress.percent > 0" cx="32" cy="32" r="26" class="cl-ring-fill" :stroke-dasharray="dash" transform="rotate(-90 32 32)" />
        <text x="32" y="37" text-anchor="middle" class="cl-ring-text">{{ progress.percent }}%</text>
      </svg>
      <div class="cl-hero-info">
        <h3>{{ tr('taskChecklistPanel.subTarefas') }}</h3>
        <p data-test="checklist-summary">
          <template v-if="progress.total"><b>{{ progress.done }}</b> {{ tr('taskChecklistPanel.de') }} <b>{{ progress.total }}</b> {{ progress.total === 1 ? tl('concluída') : tl('concluídas') }}</template>
          <template v-else>{{ tr('taskChecklistPanel.quebreATarefaEmPassos') }}</template>
        </p>
        <div v-if="progress.total" class="cl-bar" aria-hidden="true">
          <i class="cl-bar-done" :style="{ width: `${(progress.done / progress.total) * 100}%` }" />
          <i class="cl-bar-doing" :style="{ width: `${(progress.doing / progress.total) * 100}%` }" />
        </div>
      </div>
      <ul v-if="progress.total" class="cl-kpis">
        <li class="cl-kpi cl-kpi--todo"><b>{{ progress.todo }}</b><span>{{ tr('taskChecklistPanel.aFazer') }}</span></li>
        <li class="cl-kpi cl-kpi--doing"><b>{{ progress.doing }}</b><span>{{ tr('taskChecklistPanel.emAndamento') }}</span></li>
        <li class="cl-kpi cl-kpi--done"><b>{{ progress.done }}</b><span>{{ tr('taskChecklistPanel.concluidas') }}</span></li>
      </ul>
    </header>

    <form class="cl-add" @submit.prevent.stop="add">
      <span class="cl-add-plus"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14" /><path d="M5 12h14" /></svg></span>
      <input ref="newInput" v-model="newTitle" class="cl-add-input" data-test="checklist-new" :maxlength="MAX_CHECKLIST_TITLE" :placeholder="tr('taskChecklistPanel.adicionarSubTarefaEPressionar')" :aria-label="tr('taskChecklistPanel.novaSubTarefa')" />
      <button type="submit" class="cl-add-btn" data-test="checklist-add" :disabled="!canAdd">{{ tr('common.adicionar') }}</button>
    </form>
    <p v-if="error" class="cl-error" role="alert" data-test="checklist-error">{{ error }}</p>

    <div v-if="items.length" class="cl-filters" role="group" :aria-label="tr('taskChecklistPanel.filtrarSubTarefas')">
      <button v-for="f in filters" :key="f.key" type="button" class="cl-filter" :class="[{ on: filter === f.key }, `cl-filter--${f.key}`]" @click="filter = f.key">{{ f.label }} <b>{{ f.count }}</b></button>
    </div>

    <p v-if="loading" class="cl-empty">{{ tr('taskChecklistPanel.carregandoSubTarefas') }}</p>
    <div v-else-if="!items.length" class="cl-empty cl-empty--hero" data-test="checklist-empty">
      <svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="16" rx="3" /><path d="m7.5 12 2.5 2.5 5-5.5" /></svg>
      <b>{{ tr('taskChecklistPanel.nenhumaSubTarefaAinda') }}</b>
      <span>{{ tr('taskChecklistPanel.adicioneOsPassosDestaTarefa') }}</span>
    </div>
    <p v-else-if="!visible.length" class="cl-empty">{{ tr('taskChecklistPanel.nenhumaSubTarefaNesteEstado') }}</p>

    <ul v-else class="cl-list" data-test="checklist-list">
      <li v-for="item in visible" :key="item.id" class="cl-item" :class="[`is-${item.status.toLowerCase()}`, { editing: item.id === editingId }]" :data-status="item.status" data-test="checklist-item">
        <button
          type="button" class="cl-check" :aria-label="item.status === 'Done' ? tl('Desmarcar sub-tarefa') : tl('Marcar como concluída')" :aria-pressed="item.status === 'Done'"
          :title="item.status === 'Done' ? tl('Voltar para a fazer') : tl('Concluir')" data-test="checklist-toggle" @click="toggle(item)"
        >
          <svg v-if="item.status === 'Done'" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.4" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12.5 4.5 4.5L19 7.5" /></svg>
          <i v-else-if="item.status === 'Doing'" class="cl-pulse" />
        </button>

        <div class="cl-body">
          <input
            v-if="item.id === editingId" v-model="editTitle" class="cl-edit" data-test="checklist-edit-input" :maxlength="MAX_CHECKLIST_TITLE" :aria-label="tr('taskChecklistPanel.tituloDaSubTarefa')"
            @keydown.enter.prevent="saveEdit(item)" @keydown.esc.stop.prevent="editingId = null" @blur="saveEdit(item)"
          />
          <p v-else class="cl-title" data-test="checklist-title" @dblclick="startEdit(item)">{{ item.title }}</p>

          <ol class="cl-trail" :aria-label="tr('taskChecklistPanel.linhaDoTempo')">
            <li class="cl-step"><i /><span>{{ tr('taskChecklistPanel.criada') }} <time :datetime="item.createdAt">{{ stampLabel(item.createdAt) }}</time></span></li>
            <li v-if="item.startedAt" class="cl-step cl-step--start" data-test="checklist-started"><i /><span>{{ tr('taskChecklistPanel.iniciada') }} <time :datetime="item.startedAt">{{ stampLabel(item.startedAt) }}</time></span></li>
            <li v-if="item.completedAt" class="cl-step cl-step--done" data-test="checklist-completed"><i /><span>{{ tr('taskChecklistPanel.concluida') }} <time :datetime="item.completedAt">{{ stampLabel(item.completedAt) }}</time></span></li>
            <li v-if="elapsedLabel(item)" class="cl-elapsed" data-test="checklist-elapsed" :title="tr('taskChecklistPanel.tempoEntreOInicioE')">{{ elapsedLabel(item) }}</li>
          </ol>
        </div>

        <div class="cl-tools">
          <template v-if="deletingId === item.id">
            <span class="cl-confirm">{{ tr('common.excluir2') }}</span>
            <button type="button" class="cl-ico cl-ico--danger" data-test="checklist-delete-confirm" @click="emit('remove', item.id); deletingId = null">{{ tr('common.sim') }}</button>
            <button type="button" class="cl-ico" @click="deletingId = null">{{ tr('common.nao') }}</button>
          </template>
          <template v-else>
            <button v-if="item.status === 'Todo'" type="button" class="cl-act cl-act--start" data-test="checklist-start" @click="setStatus(item, 'Doing')">
              <svg width="11" height="11" viewBox="0 0 24 24" fill="currentColor"><path d="M7 4.5v15a1 1 0 0 0 1.5.86l12-7.5a1 1 0 0 0 0-1.72l-12-7.5A1 1 0 0 0 7 4.5z" /></svg>{{ tr('taskChecklistPanel.iniciar') }}
            </button>
            <button v-else-if="item.status === 'Doing'" type="button" class="cl-act cl-act--finish" data-test="checklist-finish" @click="setStatus(item, 'Done')">
              <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12.5 4.5 4.5L19 7.5" /></svg>{{ tr('common.concluir') }}
            </button>
            <button v-else type="button" class="cl-act" data-test="checklist-reopen" @click="setStatus(item, 'Doing')">{{ tr('taskChecklistPanel.reabrir') }}</button>
            <button type="button" class="cl-ico" :title="tr('taskChecklistPanel.editarTitulo')" :aria-label="tr('common.editar')" data-test="checklist-edit" @click="startEdit(item)"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z" /></svg></button>
            <button type="button" class="cl-ico cl-ico--danger" :title="tr('common.excluir')" :aria-label="tr('common.excluir')" data-test="checklist-delete" @click="deletingId = item.id"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg></button>
          </template>
        </div>
      </li>
    </ul>
  </section>
</template>

<style scoped>
.cl { --todo: #8d8780; --doing: #0a6fb8; --done: #2b9a57; display: flex; flex-direction: column; gap: 0.85rem; padding: 1rem 1.1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-xs); }

/* resumo */
.cl-hero { display: flex; flex-wrap: wrap; align-items: center; gap: 1rem 1.25rem; padding: 0.9rem 1rem; background: radial-gradient(120% 140% at 0% 0%, var(--c-primary-50), transparent 65%), var(--c-surface-2); border: 1px solid var(--c-primary-200); border-radius: var(--radius-md); }
.cl-ring { flex: none; }
.cl-ring-track { fill: none; stroke: var(--c-surface-3); stroke-width: 6; }
.cl-ring-fill { fill: none; stroke: var(--done); stroke-width: 6; stroke-linecap: round; transition: stroke-dasharray 0.5s var(--ease); }
.cl-ring-text { font-size: 15px; font-weight: 800; fill: var(--c-ink); font-variant-numeric: tabular-nums; }
.cl-hero-info { flex: 1 1 12rem; min-width: 0; }
.cl-hero-info h3 { margin: 0; font-size: var(--fs-sm); font-weight: 800; letter-spacing: 0.02em; color: var(--c-primary); }
.cl-hero-info p { margin: 0.15rem 0 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.cl-hero-info p b { color: var(--c-ink); font-variant-numeric: tabular-nums; }
.cl-bar { display: flex; height: 7px; margin-top: 0.55rem; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.cl-bar i { display: block; height: 100%; transition: width 0.45s var(--ease); }
.cl-bar-done { background: linear-gradient(90deg, #3fb56e, var(--done)); }
.cl-bar-doing { background: repeating-linear-gradient(135deg, var(--doing), var(--doing) 4px, #4d9ad1 4px, #4d9ad1 8px); }
.cl-kpis { display: flex; gap: 0.5rem; margin: 0; padding: 0; list-style: none; }
.cl-kpi { display: flex; flex-direction: column; align-items: center; min-width: 4.4rem; padding: 0.4rem 0.7rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 12px; }
.cl-kpi b { font-size: 1.15rem; font-weight: 800; line-height: 1.1; font-variant-numeric: tabular-nums; }
.cl-kpi span { font-size: 0.64rem; font-weight: 700; color: var(--c-text-muted); }
.cl-kpi--todo b { color: var(--todo); }
.cl-kpi--doing b { color: var(--doing); }
.cl-kpi--done b { color: var(--done); }

/* adicionar */
.cl-add { display: flex; align-items: center; gap: 0.6rem; padding: 0.35rem 0.4rem 0.35rem 0.6rem; background: var(--c-surface); border: 1.5px dashed var(--c-primary-200); border-radius: var(--radius-pill); transition: border-color var(--dur-1), box-shadow var(--dur-1), background-color var(--dur-1); }
.cl-add:focus-within { background: var(--c-surface); border-style: solid; border-color: var(--c-primary); box-shadow: var(--ring); }
.cl-add-plus { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.6rem; height: 1.6rem; color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border-radius: 50%; }
.cl-add-input { flex: 1; min-width: 0; padding: 0.35rem 0; font: inherit; font-size: var(--fs-sm); color: var(--c-text); background: none; border: none; outline: none; }
.cl-add-btn { padding: 0.4rem 1rem; font: inherit; font-size: var(--fs-xs); font-weight: 800; color: #fff; cursor: pointer; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border: 0; border-radius: var(--radius-pill); transition: filter var(--dur-1), opacity var(--dur-1); }
.cl-add-btn:hover:not(:disabled) { filter: brightness(1.08); }
.cl-add-btn:disabled { cursor: not-allowed; opacity: 0.4; }
.cl-error { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }

/* filtros */
.cl-filters { display: flex; flex-wrap: wrap; gap: 0.35rem; }
.cl-filter { --kc: var(--c-primary); padding: 0.2rem 0.7rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.cl-filter--Todo { --kc: var(--todo); }
.cl-filter--Doing { --kc: var(--doing); }
.cl-filter--Done { --kc: var(--done); }
.cl-filter:hover { color: var(--kc); border-color: var(--kc); }
.cl-filter.on { color: #fff; background: var(--kc); border-color: var(--kc); box-shadow: 0 6px 12px -6px var(--kc); }
.cl-filter b { margin-left: 0.15rem; font-variant-numeric: tabular-nums; }

/* vazio */
.cl-empty { margin: 0; padding: 1rem 0.5rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); }
.cl-empty--hero { display: flex; flex-direction: column; align-items: center; gap: 0.3rem; padding: 1.8rem 1rem; color: var(--c-text-faint); border: 1.5px dashed var(--c-border-strong); border-radius: var(--radius-md); }
.cl-empty--hero b { font-size: var(--fs-sm); color: var(--c-text); }
.cl-empty--hero span { max-width: 26rem; font-size: var(--fs-xs); color: var(--c-text-muted); }

/* lista */
.cl-list { display: flex; flex-direction: column; gap: 0.5rem; max-height: 28rem; margin: 0; padding: 0 0.25rem 0 0; overflow-y: auto; list-style: none; }
.cl-item { --kc: var(--todo); display: flex; align-items: flex-start; gap: 0.75rem; padding: 0.7rem 0.85rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-left: 3px solid var(--kc); border-radius: 12px; animation: cl-in 0.25s var(--ease); transition: border-color var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease), background-color var(--dur-1); }
.cl-item.is-doing { --kc: var(--doing); background: color-mix(in srgb, var(--doing) 6%, var(--c-surface)); }
.cl-item.is-done { --kc: var(--done); }
.cl-item:hover { border-color: color-mix(in srgb, var(--kc) 45%, var(--c-border)); box-shadow: var(--shadow-sm); }
.cl-item.editing { box-shadow: 0 0 0 2px var(--c-accent-amber); }
@keyframes cl-in { from { opacity: 0; transform: translateY(6px); } to { opacity: 1; transform: none; } }

.cl-check { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.6rem; height: 1.6rem; margin-top: 0.05rem; padding: 0; color: #fff; cursor: pointer; background: var(--c-surface); border: 2px solid var(--kc); border-radius: 50%; transition: transform var(--dur-1) var(--ease), background-color var(--dur-1), box-shadow var(--dur-1); }
.cl-check:hover { transform: scale(1.12); box-shadow: 0 0 0 4px color-mix(in srgb, var(--kc) 18%, transparent); }
.cl-check:focus-visible { outline: none; box-shadow: var(--ring); }
.is-done .cl-check { background: var(--done); }
.cl-pulse { width: 0.55rem; height: 0.55rem; background: var(--doing); border-radius: 50%; animation: cl-pulse 1.8s ease-in-out infinite; }
@keyframes cl-pulse { 0%, 100% { box-shadow: 0 0 0 0 #0a6fb860; } 50% { box-shadow: 0 0 0 5px #0a6fb800; } }

.cl-body { flex: 1; min-width: 0; }
.cl-title { margin: 0; font-size: var(--fs-sm); font-weight: 700; line-height: 1.4; overflow-wrap: anywhere; color: var(--c-ink); cursor: text; }
.is-done .cl-title { color: var(--c-text-muted); text-decoration: line-through; text-decoration-color: #0004; }
.cl-edit { box-sizing: border-box; width: 100%; padding: 0.3rem 0.55rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: var(--c-ink); background: var(--c-surface); border: 1px solid var(--c-primary); border-radius: var(--radius-sm); outline: none; box-shadow: var(--ring); }

/* linha do tempo: criada → iniciada → concluída */
.cl-trail { display: flex; flex-wrap: wrap; align-items: center; gap: 0.2rem 0.9rem; margin: 0.4rem 0 0; padding: 0; list-style: none; font-size: 0.7rem; color: var(--c-text-muted); }
.cl-step { display: inline-flex; align-items: center; gap: 0.35rem; }
.cl-step i { width: 0.45rem; height: 0.45rem; background: var(--c-border-strong); border-radius: 50%; }
.cl-step time { font-weight: 700; font-variant-numeric: tabular-nums; color: var(--c-text); }
.cl-step--start i { background: var(--doing); }
.cl-step--start time { color: var(--doing); }
.cl-step--done i { background: var(--done); }
.cl-step--done time { color: var(--done); }
.cl-elapsed { padding: 0.05rem 0.55rem; font-weight: 800; color: var(--done); background: color-mix(in srgb, var(--done) 13%, transparent); border-radius: var(--radius-pill); }

/* ações */
.cl-tools { display: flex; flex: none; align-items: center; gap: 0.2rem; }
.cl-confirm { font-size: var(--fs-xs); font-weight: 700; color: var(--c-danger); }
.cl-act { display: inline-flex; align-items: center; gap: 0.3rem; padding: 0.25rem 0.7rem; font: inherit; font-size: var(--fs-xs); font-weight: 800; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.cl-act:hover { color: var(--c-primary); border-color: var(--c-primary-200); background: var(--c-primary-50); }
.cl-act--start { color: var(--doing); border-color: color-mix(in srgb, var(--doing) 40%, transparent); }
.cl-act--start:hover { color: #fff; background: var(--doing); border-color: var(--doing); }
.cl-act--finish { color: #fff; background: linear-gradient(135deg, #3fb56e, var(--done)); border-color: transparent; box-shadow: 0 6px 12px -6px var(--done); }
.cl-act--finish:hover { color: #fff; background: linear-gradient(135deg, #3fb56e, var(--done)); filter: brightness(1.08); }
.cl-act:focus-visible { outline: none; box-shadow: var(--ring); }
.cl-ico { display: inline-flex; align-items: center; justify-content: center; min-width: 1.8rem; height: 1.8rem; padding: 0 0.4rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: none; border: 0; border-radius: 8px; opacity: 0.55; transition: color var(--dur-1), background-color var(--dur-1), opacity var(--dur-1); }
.cl-item:hover .cl-ico, .cl-ico:focus-visible { opacity: 1; }
.cl-ico:hover { color: var(--c-primary); background: var(--c-primary-50); }
.cl-ico--danger:hover { color: var(--c-danger); background: var(--c-danger-bg); }
.cl-ico:focus-visible { outline: none; box-shadow: var(--ring); }

@media (max-width: 640px) {
  .cl-item { flex-wrap: wrap; }
  .cl-body { flex-basis: calc(100% - 3rem); }
  .cl-tools { margin-left: 2.35rem; }
  .cl-kpis { width: 100%; }
  .cl-kpi { flex: 1; }
}
@media (prefers-reduced-motion: reduce) { .cl-item, .cl-pulse { animation: none; } .cl-ring-fill, .cl-bar i { transition: none; } }
</style>
