<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, reactive, ref } from 'vue'
import {
  IMPACT_CATEGORIES, IMPACT_CATEGORY_LABELS, impactReasonLabel, IMPACT_SEVERITIES, IMPACT_SEVERITY_COLORS, IMPACT_SEVERITY_LABELS, MAX_IMPACT_DESCRIPTION,
  openImpacts, type ImpactInput, type ImpactReason, type TaskImpact,
} from '@/domain/impacts/Impact'
import ImpactReasonsModal from './ImpactReasonsModal.vue'
import { formatBR } from '@/domain/schedules/dates'
const { tr, tl } = useI18n()

const props = defineProps<{ impacts: TaskImpact[]; reasons?: ImpactReason[]; saving?: boolean; error?: string }>()
const emit = defineEmits<{
  add: [input: ImpactInput]
  update: [id: string, input: ImpactInput, resolved: boolean]
  remove: [id: string]
  'reason-add': [name: string]
  'reason-update': [id: string, name: string]
  'reason-remove': [id: string]
}>()

const blank = (): ImpactInput => ({ category: 'Dependency', reason: null, severity: 'Medium', description: '', delayDays: 0 })
const form = reactive<ImpactInput>(blank())
const managing = ref(false)

// O select guarda "cat:<categoria>" (motivos padrão) ou "reason:<texto>" (motivos do projeto).
const motive = computed({
  get: () => (form.reason ? `reason:${form.reason}` : `cat:${form.category}`),
  set: (key: string) => {
    if (key.startsWith('reason:')) Object.assign(form, { category: 'Other', reason: key.slice(7) })
    else Object.assign(form, { category: key.slice(4), reason: null })
  },
})
// Motivo de um impacto antigo que já saiu do catálogo continua selecionável enquanto se edita.
const orphanReason = computed(() => (form.reason && !(props.reasons ?? []).some((r) => r.name === form.reason) ? form.reason : null))

const editingId = ref<string | null>(null)
const open = computed(() => openImpacts(props.impacts))
const isEditing = computed(() => editingId.value !== null)

function reset() {
  Object.assign(form, blank())
  editingId.value = null
}

function edit(i: TaskImpact) {
  editingId.value = i.id
  Object.assign(form, { category: i.category, reason: i.reason ?? null, severity: i.severity, description: i.description, delayDays: i.delayDays })
}

function submit() {
  const input = { ...form, delayDays: Number(form.delayDays) || 0 }
  if (editingId.value) {
    const current = props.impacts.find((i) => i.id === editingId.value)
    emit('update', editingId.value, input, current?.resolved ?? false)
  } else {
    emit('add', input)
  }
  reset()
}

const toggle = (i: TaskImpact) => emit('update', i.id, { category: i.category, reason: i.reason ?? null, severity: i.severity, description: i.description, delayDays: i.delayDays }, !i.resolved)
const day = (iso: string) => formatBR(iso.slice(0, 10))
</script>

<template>
  <section class="imp" data-test="impacts-panel">
    <header class="imp-head">
      <h3>{{ tr('taskImpactsPanel.impactos') }}</h3>
      <span class="imp-count" :class="{ 'is-clear': !open.length }" data-test="impacts-open">{{ open.length ? tr('taskImpactsPanel.lengthEmAberto', { length: open.length }) : tl('Nenhum em aberto') }}</span>
    </header>
    <p class="imp-help">{{ tr('taskImpactsPanel.registreOMotivoDeUm') }}</p>

    <ul v-if="impacts.length" class="imp-list">
      <li v-for="i in impacts" :key="i.id" class="imp-item" :class="{ 'is-resolved': i.resolved }" :style="{ '--sev': IMPACT_SEVERITY_COLORS[i.severity] }" data-test="impact-item">
        <div class="imp-top">
          <span class="chip" data-test="impact-category">{{ impactReasonLabel(i) }}</span>
          <span class="sev" data-test="impact-severity"><i />{{ IMPACT_SEVERITY_LABELS[i.severity] }}</span>
          <span v-if="i.delayDays" class="delay" data-test="impact-delay">+{{ i.delayDays }} {{ i.delayDays === 1 ? 'dia' : 'dias' }}</span>
          <span v-if="i.resolved" class="done" data-test="impact-resolved">{{ tr('taskImpactsPanel.resolvido') }}</span>
        </div>
        <p class="imp-text" data-test="impact-description">{{ i.description }}</p>
        <div class="imp-foot">
          <span class="meta">{{ i.createdBy }} · {{ day(i.createdAt) }}<template v-if="i.resolvedAt">{{ ' ' + tr('taskImpactsPanel.resolvidoEmN', { n: day(i.resolvedAt) }) }}</template></span>
          <span class="actions">
            <button type="button" class="link" data-test="impact-toggle" :disabled="saving" @click="toggle(i)">{{ i.resolved ? tl('Reabrir') : tl('Marcar como resolvido') }}</button>
            <button type="button" class="link" data-test="impact-edit" :disabled="saving" @click="edit(i)">{{ tr('common.editar') }}</button>
            <button type="button" class="link link--danger" data-test="impact-remove" :disabled="saving" @click="emit('remove', i.id)">{{ tr('common.excluir') }}</button>
          </span>
        </div>
      </li>
    </ul>
    <p v-else class="imp-empty" data-test="impacts-empty">{{ tr('taskImpactsPanel.nenhumImpactoRegistradoNestaAtividad') }}</p>

    <div class="imp-form" data-test="impact-form">
      <h4>{{ isEditing ? tl('Editar impacto') : tl('Novo impacto') }}</h4>
      <div class="row">
        <label class="field">
          <span class="motive-label">
            <button type="button" class="motive-btn" :title="tr('taskImpactsPanel.gerenciarMotivos')" :aria-label="tr('taskImpactsPanel.gerenciarMotivos')" data-test="reasons-toggle" @click="managing = true">
              <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 6h10" /><path d="M4 12h6" /><path d="M4 18h10" /><circle cx="18" cy="6" r="2" /><circle cx="14" cy="12" r="2" /><circle cx="18" cy="18" r="2" /></svg>
            </button>
            {{ tr('taskImpactsPanel.motivo') }}
          </span>
          <select v-model="motive" class="app-field-select" data-test="impact-form-category">
            <option v-for="c in IMPACT_CATEGORIES" :key="c" :value="`cat:${c}`">{{ IMPACT_CATEGORY_LABELS[c] }}</option>
            <optgroup v-if="(reasons ?? []).length || orphanReason" :label="tr('taskImpactsPanel.doProjeto')">
              <option v-if="orphanReason" :value="`reason:${orphanReason}`">{{ orphanReason }}</option>
              <option v-for="r in reasons" :key="r.id" :value="`reason:${r.name}`">{{ r.name }}</option>
            </optgroup>
          </select>
        </label>
        <label class="field field--days">
          <span>{{ tr('taskImpactsPanel.diasDeAtraso') }}</span>
          <input v-model.number="form.delayDays" class="app-field-input" type="number" min="0" max="3650" data-test="impact-form-days" />
        </label>
      </div>
      <fieldset class="field">
        <legend>{{ tr('taskImpactsPanel.severidade') }}</legend>
        <span class="sevs">
          <label v-for="s in IMPACT_SEVERITIES" :key="s" class="sev-opt" :class="{ 'is-on': form.severity === s }" :style="{ '--sev': IMPACT_SEVERITY_COLORS[s] }">
            <input v-model="form.severity" type="radio" name="severity" :value="s" :data-test="`impact-form-sev-${s}`" />{{ IMPACT_SEVERITY_LABELS[s] }}
          </label>
        </span>
      </fieldset>
      <label class="field">
        <span>{{ tr('taskImpactsPanel.descricaoDoImpacto') }}</span>
        <textarea v-model="form.description" class="app-field-input" rows="3" :maxlength="MAX_IMPACT_DESCRIPTION" :placeholder="tr('taskImpactsPanel.oQueAconteceuEPor')" data-test="impact-form-description" />
      </label>
      <p v-if="error" class="imp-erro" role="alert" data-test="impact-error">{{ error }}</p>
      <div class="imp-buttons">
        <button v-if="isEditing" type="button" class="app-btn app-btn--outline" data-test="impact-cancel" @click="reset">{{ tr('taskImpactsPanel.cancelarEdicao') }}</button>
        <button type="button" class="app-btn app-btn--primary" data-test="impact-submit" :disabled="saving" @click="submit">{{ isEditing ? tl('Salvar impacto') : tl('Registrar impacto') }}</button>
      </div>
    </div>
  <ImpactReasonsModal
      :open="managing" :reasons="reasons ?? []" :saving="saving" :error="error"
      @close="managing = false" @add="(n) => emit('reason-add', n)" @update="(id, n) => emit('reason-update', id, n)" @remove="(id) => emit('reason-remove', id)"
    />
  </section>
</template>

<style scoped>
.imp { display: flex; flex-direction: column; gap: 0.75rem; }
.imp-head { display: flex; align-items: center; gap: 0.7rem; }
.imp-head h3 { margin: 0; font-size: 1rem; font-weight: 800; color: var(--c-ink); }
.imp-count { padding: 0.1rem 0.65rem; font-size: var(--fs-xs); font-weight: 700; color: var(--t-bad-fg); background: var(--t-bad-bg); border-radius: var(--radius-pill); }
.imp-count.is-clear { color: var(--t-ok-fg); background: var(--t-ok-bg); }
.imp-help { margin: -0.4rem 0 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.imp-list { display: flex; flex-direction: column; gap: 0.55rem; margin: 0; padding: 0; list-style: none; }
.imp-item { --sev: #888; padding: 0.7rem 0.85rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-left: 4px solid var(--sev); border-radius: 12px; }
.imp-item.is-resolved { opacity: 0.7; border-left-color: var(--c-border-strong); }
.imp-top { display: flex; flex-wrap: wrap; align-items: center; gap: 0.35rem 0.6rem; }
.chip { padding: 0.1rem 0.6rem; font-size: 0.7rem; font-weight: 700; color: var(--c-primary); background: var(--c-primary-50); border-radius: var(--radius-pill); }
.sev { display: inline-flex; align-items: center; gap: 0.3rem; font-size: 0.7rem; font-weight: 700; color: var(--c-text-muted); }
.sev i { width: 0.55rem; height: 0.55rem; background: var(--sev); border-radius: 50%; }
.delay { margin-left: auto; padding: 0.1rem 0.55rem; font-size: 0.7rem; font-weight: 800; font-variant-numeric: tabular-nums; color: var(--t-bad-fg); background: var(--t-bad-bg); border-radius: var(--radius-pill); }
.done { padding: 0.1rem 0.55rem; font-size: 0.68rem; font-weight: 700; color: var(--t-ok-fg); background: var(--t-ok-bg); border-radius: var(--radius-pill); }
.imp-text { margin: 0.4rem 0 0; font-size: var(--fs-sm); line-height: 1.45; white-space: pre-wrap; color: var(--c-text); }
.imp-foot { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.3rem 0.8rem; margin-top: 0.5rem; }
.meta { font-size: 0.7rem; color: var(--c-text-faint); }
.actions { display: inline-flex; gap: 0.8rem; }
.link { padding: 0; font: inherit; font-size: 0.74rem; font-weight: 600; color: var(--c-primary); text-decoration: underline; cursor: pointer; background: none; border: none; }
.link:disabled { opacity: 0.5; cursor: not-allowed; }
.link--danger { color: var(--c-danger); }
.imp-empty { margin: 0; padding: 0.8rem 1rem; font-size: var(--fs-sm); color: var(--c-text-muted); background: var(--c-surface-2); border: 1px dashed var(--c-border-strong); border-radius: 12px; }
.imp-form { display: flex; flex-direction: column; gap: 0.7rem; padding: 0.9rem 1rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: 14px; }
.imp-form h4 { margin: 0; font-size: 0.82rem; font-weight: 800; letter-spacing: 0.04em; text-transform: uppercase; color: var(--c-text-muted); }
.row { display: grid; grid-template-columns: minmax(0, 1fr) 8rem; gap: 0.7rem; }
.field { display: flex; flex-direction: column; gap: 0.3rem; min-width: 0; padding: 0; margin: 0; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); border: none; }
.field legend { padding: 0; margin-bottom: 0.3rem; font-size: var(--fs-xs); font-weight: 700; }
.sevs { display: inline-flex; gap: 0.4rem; }
.sev-opt { --sev: #888; display: inline-flex; align-items: center; padding: 0.3rem 0.85rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); transition: all var(--dur-1); }
.sev-opt input { position: absolute; opacity: 0; pointer-events: none; }
.sev-opt:hover { border-color: var(--sev); }
.sev-opt.is-on { color: #fff; background: var(--sev); border-color: var(--sev); }
.sev-opt:focus-within { box-shadow: var(--ring); }
.motive-label { display: inline-flex; align-items: center; gap: 0.4rem; }
.motive-btn { display: inline-flex; align-items: center; justify-content: center; width: 1.35rem; height: 1.35rem; padding: 0; color: var(--c-primary); cursor: pointer; background: var(--c-primary-50); border: none; border-radius: 6px; transition: all var(--dur-1) var(--ease); }
.motive-btn:hover { color: #fff; background: var(--c-primary); }
.motive-btn:focus-visible { outline: none; box-shadow: var(--ring); }
.imp-erro { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.imp-buttons { display: flex; justify-content: flex-end; gap: 0.6rem; }
@media (max-width: 560px) { .row { grid-template-columns: 1fr; } }
</style>
