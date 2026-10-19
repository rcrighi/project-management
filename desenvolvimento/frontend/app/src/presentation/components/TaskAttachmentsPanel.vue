<script setup lang="ts">
import { locale, useI18n } from '../i18n'
import { computed, ref } from 'vue'
import {
  ATTACHMENT_KINDS, ATTACHMENT_KIND_COLORS, ATTACHMENT_KIND_LABELS, MAX_ATTACHMENT_BYTES, MAX_ATTACHMENT_DESCRIPTION, formatSize, suggestKind, validateFile,
  type AttachmentInput, type AttachmentKind, type AttachmentUpdate, type TaskAttachment,
} from '@/domain/attachments/Attachment'
import { formatBR } from '@/domain/schedules/dates'
const { tr, tl } = useI18n()

/** Aba "Anexos": envia arquivos para a tarefa, classificados e descritos, mostrando quando e quem anexou. */
const props = defineProps<{ attachments: TaskAttachment[]; loading?: boolean; saving?: boolean; error?: string }>()
const emit = defineEmits<{
  add: [input: AttachmentInput]
  update: [id: string, input: AttachmentUpdate]
  remove: [id: string]
  download: [attachment: TaskAttachment]
}>()

const picker = ref<HTMLInputElement | null>(null)
const file = ref<File | null>(null)
const kind = ref<AttachmentKind>('Document')
const description = ref('')
const localError = ref('')
const dragging = ref(false)
const editingId = ref<string | null>(null)
const deletingId = ref<string | null>(null)
const filter = ref<AttachmentKind | 'all'>('all')

const visible = computed(() => (filter.value === 'all' ? props.attachments : props.attachments.filter((a) => a.kind === filter.value)))
const counts = computed(() => {
  const c = {} as Record<AttachmentKind, number>
  for (const k of ATTACHMENT_KINDS) c[k] = props.attachments.filter((a) => a.kind === k).length
  return c
})
const totalSize = computed(() => props.attachments.reduce((sum, a) => sum + a.sizeBytes, 0))
const canSubmit = computed(() => !props.saving && (editingId.value !== null || file.value !== null) && description.value.length <= MAX_ATTACHMENT_DESCRIPTION)

function reset() {
  file.value = null
  kind.value = 'Document'
  description.value = ''
  editingId.value = null
  localError.value = ''
  if (picker.value) picker.value.value = ''
}

function choose(picked: File | null | undefined) {
  localError.value = ''
  if (!picked) return
  try {
    validateFile(picked)
  } catch (e) {
    localError.value = e instanceof Error ? e.message : tl('Arquivo inválido.')
    return
  }
  editingId.value = null
  file.value = picked
  kind.value = suggestKind(picked.name, picked.type)
}

const onPick = (e: Event) => choose((e.target as HTMLInputElement).files?.[0])
function onDrop(e: DragEvent) {
  dragging.value = false
  choose(e.dataTransfer?.files?.[0])
}

function submit() {
  if (!canSubmit.value) return
  if (editingId.value) {
    emit('update', editingId.value, { kind: kind.value, description: description.value })
    reset()
    return
  }
  emit('add', { kind: kind.value, file: file.value!, description: description.value })
  reset()
}

function edit(a: TaskAttachment) {
  file.value = null
  editingId.value = a.id
  kind.value = a.kind
  description.value = a.description
  deletingId.value = null
}

const extOf = (name: string) => (name.includes('.') ? name.split('.').pop()!.slice(0, 4).toUpperCase() : 'ARQ')
const initials = (name: string) => name.split(/[\s._-]+/).filter(Boolean).slice(0, 2).map((p) => p[0]!.toUpperCase()).join('') || '?'
const stamp = (iso: string) => {
  const d = new Date(iso)
  return tr('attachments.stamp', { date: formatBR(`${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`), time: d.toLocaleTimeString(locale.value, { hour: '2-digit', minute: '2-digit' }) })
}
</script>

<template>
  <section class="at" data-test="attachments-panel">
    <header class="at-head">
      <h3>
        <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M21.4 11.6 12.2 20.8a5.5 5.5 0 0 1-7.8-7.8l9.2-9.2a3.7 3.7 0 0 1 5.2 5.2l-9.2 9.2a1.8 1.8 0 0 1-2.6-2.6l8.5-8.5" /></svg>
        {{ tr('taskAttachmentsPanel.anexosDaTarefa') }}
      </h3>
      <span class="at-count">{{ attachments.length }} {{ attachments.length === 1 ? 'arquivo' : 'arquivos' }}<template v-if="attachments.length"> · {{ formatSize(totalSize) }}</template></span>
    </header>

    <form class="at-form" :class="{ 'is-editing': editingId }" @submit.prevent.stop="submit">
      <p v-if="editingId" class="at-editing">{{ tr('taskAttachmentsPanel.editandoClassificacaoEDescricao') }} <button type="button" @click="reset">{{ tr('taskAttachmentsPanel.cancelar') }}</button></p>

      <label
        v-else-if="!file" class="at-drop" :class="{ 'is-over': dragging }" data-test="attachment-drop"
        @dragover.prevent="dragging = true" @dragleave="dragging = false" @drop.prevent="onDrop"
      >
        <input ref="picker" type="file" class="at-input" data-test="attachment-file" @change="onPick" />
        <span class="at-drop-ico"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 16V4" /><path d="m7 9 5-5 5 5" /><path d="M4 16v3a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-3" /></svg></span>
        <span class="at-drop-text"><b>{{ tr('taskAttachmentsPanel.arrasteUmArquivo') }}</b> {{ tr('taskAttachmentsPanel.ouCliqueParaEscolher') }}</span>
        <small>{{ tr('taskAttachmentsPanel.ateNPorArquivo', { n: formatSize(MAX_ATTACHMENT_BYTES) }) }}</small>
      </label>

      <div v-else class="at-picked" data-test="attachment-picked">
        <span class="at-ext" :style="{ '--kc': ATTACHMENT_KIND_COLORS[kind] }">{{ extOf(file.name) }}</span>
        <span class="at-picked-info"><b>{{ file.name }}</b><small>{{ formatSize(file.size) }}</small></span>
        <button type="button" class="at-ico" :title="tr('taskAttachmentsPanel.trocarArquivo')" :aria-label="tr('taskAttachmentsPanel.removerArquivoEscolhido')" @click="reset">
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
        </button>
      </div>

      <template v-if="file || editingId">
        <div class="at-kinds" role="radiogroup" :aria-label="tr('taskAttachmentsPanel.tipoDeArquivo')">
          <button v-for="k in ATTACHMENT_KINDS" :key="k" type="button" role="radio" :aria-checked="kind === k" class="at-kind" :class="{ on: kind === k }" :style="{ '--kc': ATTACHMENT_KIND_COLORS[k] }" :data-test="`attachment-kind-${k}`" @click="kind = k">
            <i />{{ ATTACHMENT_KIND_LABELS[k] }}
          </button>
        </div>
        <textarea v-model="description" class="app-field-input at-text" rows="2" data-test="attachment-description" :maxlength="MAX_ATTACHMENT_DESCRIPTION" :aria-label="tr('taskAttachmentsPanel.descricaoDoArquivo')" :placeholder="tr('taskAttachmentsPanel.descrevaOArquivoOQue')" />
        <div class="at-actions">
          <span class="at-chars" :class="{ warn: description.length > MAX_ATTACHMENT_DESCRIPTION * 0.9 }">{{ description.length }}/{{ MAX_ATTACHMENT_DESCRIPTION }}</span>
          <span class="at-grow" />
          <button type="submit" class="at-submit" data-test="attachment-submit" :disabled="!canSubmit">{{ saving ? (editingId ? tl('Salvando...') : tl('Enviando...')) : editingId ? tl('Salvar alteração') : tl('Anexar arquivo') }}</button>
        </div>
      </template>
      <p v-if="localError || error" class="at-error" role="alert" data-test="attachment-error">{{ localError || error }}</p>
    </form>

    <div v-if="attachments.length" class="at-filters" role="group" :aria-label="tr('taskAttachmentsPanel.filtrarAnexos')">
      <button type="button" :class="{ on: filter === 'all' }" @click="filter = 'all'">{{ tr('taskAttachmentsPanel.todos') }} <b>{{ attachments.length }}</b></button>
      <button v-for="k in ATTACHMENT_KINDS.filter((x) => counts[x])" :key="k" type="button" :class="{ on: filter === k }" :style="{ '--kc': ATTACHMENT_KIND_COLORS[k] }" @click="filter = filter === k ? 'all' : k">{{ ATTACHMENT_KIND_LABELS[k] }} <b>{{ counts[k] }}</b></button>
    </div>

    <p v-if="loading" class="at-empty">{{ tr('taskAttachmentsPanel.carregandoAnexos') }}</p>
    <p v-else-if="!attachments.length" class="at-empty" data-test="attachments-empty">{{ tr('taskAttachmentsPanel.nenhumArquivoAnexadoEnvieContratos') }}</p>
    <p v-else-if="!visible.length" class="at-empty">{{ tr('taskAttachmentsPanel.nenhumAnexoDesteTipo') }}</p>

    <ul v-else class="at-list" data-test="attachment-list">
      <li v-for="a in visible" :key="a.id" class="at-item" :class="{ editing: a.id === editingId }" :style="{ '--kc': ATTACHMENT_KIND_COLORS[a.kind] }" data-test="attachment-item">
        <span class="at-ext">{{ extOf(a.fileName) }}</span>
        <div class="at-info">
          <div class="at-line">
            <b class="at-name" :title="a.fileName" data-test="attachment-name">{{ a.fileName }}</b>
            <span class="at-tag" data-test="attachment-kind">{{ ATTACHMENT_KIND_LABELS[a.kind] }}</span>
          </div>
          <p v-if="a.description" class="at-desc" data-test="attachment-desc">{{ a.description }}</p>
          <p class="at-meta">
            <span class="at-avatar" :title="a.createdBy">{{ initials(a.createdBy) }}</span>
            <span data-test="attachment-by">{{ a.createdBy }}</span>
            <span class="at-dot">·</span><span data-test="attachment-date">{{ stamp(a.createdAt) }}</span>
            <span class="at-dot">·</span><span>{{ formatSize(a.sizeBytes) }}</span>
          </p>
        </div>
        <div class="at-tools">
          <template v-if="deletingId === a.id">
            <span class="at-confirm">{{ tr('common.excluir2') }}</span>
            <button type="button" class="at-ico at-ico--danger" data-test="attachment-delete-confirm" @click="emit('remove', a.id); deletingId = null">{{ tr('common.sim') }}</button>
            <button type="button" class="at-ico" @click="deletingId = null">{{ tr('common.nao') }}</button>
          </template>
          <template v-else>
            <button type="button" class="at-ico" :title="tr('taskAttachmentsPanel.baixar')" :aria-label="tr('taskAttachmentsPanel.baixarArquivo')" data-test="attachment-download" @click="emit('download', a)"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 4v12" /><path d="m7 11 5 5 5-5" /><path d="M4 20h16" /></svg></button>
            <button type="button" class="at-ico" :title="tr('taskAttachmentsPanel.editarTipoEDescricao')" :aria-label="tr('common.editar')" data-test="attachment-edit" @click="edit(a)"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z" /></svg></button>
            <button type="button" class="at-ico at-ico--danger" :title="tr('common.excluir')" :aria-label="tr('common.excluir')" data-test="attachment-delete" @click="deletingId = a.id"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg></button>
          </template>
        </div>
      </li>
    </ul>
  </section>
</template>

<style scoped>
.at { display: flex; flex-direction: column; gap: 0.85rem; padding: 1rem 1.1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-xs); }
.at-head { display: flex; align-items: center; gap: 0.6rem; }
.at-head h3 { display: flex; align-items: center; gap: 0.5rem; margin: 0; font-size: var(--fs-sm); font-weight: 800; letter-spacing: 0.02em; color: var(--c-primary); }
.at-head h3 svg { padding: 0.3rem; box-sizing: content-box; background: var(--c-primary-50); border-radius: 8px; }
.at-count { margin-left: auto; padding: 0.1rem 0.65rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: var(--radius-pill); }
.at-grow { flex: 1; }

.at-form { display: flex; flex-direction: column; gap: 0.65rem; padding: 0.85rem; background: linear-gradient(160deg, var(--c-primary-50), var(--c-surface-2)); border: 1px solid var(--c-primary-200); border-radius: var(--radius-md); }
.at-form.is-editing { border-color: var(--c-accent-amber); background: var(--t-warn-bg); }
.at-editing { margin: 0; font-size: var(--fs-xs); font-weight: 700; color: var(--t-warn-fg); }
.at-editing button { padding: 0; font: inherit; color: inherit; text-decoration: underline; cursor: pointer; background: none; border: 0; }
.at-drop { position: relative; display: flex; flex-direction: column; align-items: center; gap: 0.25rem; padding: 1.3rem 1rem; text-align: center; cursor: pointer; background: color-mix(in srgb, var(--c-surface) 70%, transparent); border: 2px dashed var(--c-primary-200); border-radius: var(--radius-md); transition: all var(--dur-2) var(--ease); }
.at-drop:hover, .at-drop.is-over { background: var(--c-surface); border-color: var(--c-primary); box-shadow: 0 0 0 4px color-mix(in srgb, var(--c-primary) 14%, transparent); }
.at-drop.is-over { transform: scale(1.01); }
.at-drop:focus-within { border-color: var(--c-primary); box-shadow: var(--ring); }
.at-input { position: absolute; width: 1px; height: 1px; opacity: 0; pointer-events: none; }
.at-drop-ico { display: inline-flex; align-items: center; justify-content: center; width: 2.8rem; height: 2.8rem; color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border-radius: 50%; box-shadow: 0 8px 16px -8px #6e3f75b0; }
.at-drop-text { font-size: var(--fs-sm); color: var(--c-text); }
.at-drop-text b { color: var(--c-primary); }
.at-drop small { font-size: var(--fs-xs); color: var(--c-text-faint); }
.at-picked { display: flex; align-items: center; gap: 0.75rem; padding: 0.6rem 0.75rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-md); }
.at-picked-info { display: flex; flex: 1; flex-direction: column; min-width: 0; }
.at-picked-info b { overflow: hidden; font-size: var(--fs-sm); text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.at-picked-info small { font-size: var(--fs-xs); color: var(--c-text-muted); }
.at-kinds { display: flex; flex-wrap: wrap; gap: 0.35rem; }
.at-kind { --kc: #6e3f75; display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.25rem 0.7rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.at-kind i { width: 0.5rem; height: 0.5rem; background: var(--kc); border-radius: 50%; }
.at-kind:hover { color: var(--kc); border-color: var(--kc); }
.at-kind.on { color: #fff; background: var(--kc); border-color: var(--kc); box-shadow: 0 6px 12px -6px var(--kc); }
.at-kind.on i { background: #fff; }
.at-text { width: 100%; box-sizing: border-box; min-height: 3.5rem; resize: vertical; background: var(--c-surface); }
.at-actions { display: flex; align-items: center; gap: 0.75rem; }
.at-chars { font-size: var(--fs-xs); font-variant-numeric: tabular-nums; color: var(--c-text-faint); }
.at-chars.warn { color: var(--c-danger); }
.at-submit { padding: 0.5rem 1.3rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: #fff; cursor: pointer; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border: 0; border-radius: var(--radius-pill); box-shadow: 0 8px 16px -8px #6e3f75b0; transition: filter var(--dur-1), transform var(--dur-1); }
.at-submit:hover:not(:disabled) { filter: brightness(1.08); transform: translateY(-1px); }
.at-submit:disabled { cursor: not-allowed; opacity: 0.45; box-shadow: none; }
.at-error { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }

.at-filters { display: flex; flex-wrap: wrap; gap: 0.35rem; }
.at-filters button { --kc: var(--c-primary); padding: 0.2rem 0.65rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); }
.at-filters button:hover { color: var(--kc); border-color: var(--kc); }
.at-filters button.on { color: #fff; background: var(--kc); border-color: var(--kc); }
.at-filters b { margin-left: 0.15rem; }
.at-empty { margin: 0; padding: 1.2rem 0.5rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); }

.at-list { display: flex; flex-direction: column; gap: 0.55rem; max-height: 28rem; margin: 0; padding: 0 0.25rem 0 0; overflow-y: auto; list-style: none; }
.at-item { --kc: #6f6962; display: flex; align-items: flex-start; gap: 0.8rem; padding: 0.7rem 0.85rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-left: 3px solid var(--kc); border-radius: 12px; animation: at-in 0.25s var(--ease); transition: border-color var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease); }
@keyframes at-in { from { opacity: 0; transform: translateY(6px); } to { opacity: 1; transform: none; } }
.at-item:hover { border-color: color-mix(in srgb, var(--kc) 45%, var(--c-border)); box-shadow: var(--shadow-sm); }
.at-item.editing { box-shadow: 0 0 0 2px var(--c-accent-amber); }
.at-ext { --kc: #6f6962; display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.6rem; height: 2.6rem; font-size: 0.62rem; font-weight: 800; letter-spacing: 0.04em; color: var(--kc); background: color-mix(in srgb, var(--kc) 14%, #fff); border-radius: 10px; }
.at-item .at-ext { --kc: inherit; color: var(--kc); }
.at-info { flex: 1; min-width: 0; }
.at-line { display: flex; flex-wrap: wrap; align-items: center; gap: 0.3rem 0.6rem; }
.at-name { min-width: 0; overflow: hidden; font-size: var(--fs-sm); text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.at-tag { padding: 0.05rem 0.55rem; font-size: var(--fs-xs); font-weight: 800; color: var(--kc); background: color-mix(in srgb, var(--kc) 13%, transparent); border-radius: var(--radius-pill); }
.at-desc { margin: 0.3rem 0 0; font-size: var(--fs-sm); line-height: 1.5; white-space: pre-wrap; overflow-wrap: anywhere; color: var(--c-text); }
.at-meta { display: flex; flex-wrap: wrap; align-items: center; gap: 0.15rem 0.4rem; margin: 0.4rem 0 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.at-dot { color: var(--c-text-faint); }
.at-avatar { display: inline-flex; align-items: center; justify-content: center; width: 1.3rem; height: 1.3rem; font-size: 0.55rem; font-weight: 800; color: #fff; background: var(--kc); border-radius: 50%; }
.at-tools { display: flex; flex: none; align-items: center; gap: 0.2rem; }
.at-confirm { font-size: var(--fs-xs); font-weight: 700; color: var(--c-danger); }
.at-ico { display: inline-flex; align-items: center; justify-content: center; min-width: 1.8rem; height: 1.8rem; padding: 0 0.4rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: none; border: 0; border-radius: 8px; transition: color var(--dur-1), background-color var(--dur-1); }
.at-ico:hover { color: var(--c-primary); background: var(--c-primary-50); }
.at-ico--danger:hover { color: var(--c-danger); background: var(--c-danger-bg); }
.at-ico:focus-visible { outline: none; box-shadow: var(--ring); }
@media (max-width: 640px) {
  .at-item { flex-wrap: wrap; }
  .at-tools { margin-left: auto; }
}
@media (prefers-reduced-motion: reduce) { .at-item, .at-drop { animation: none; transition: none; } }
</style>
