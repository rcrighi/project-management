<script setup lang="ts">
import { locale, useI18n } from '../i18n'
import { computed, nextTick, ref } from 'vue'
import {
  COMMENT_KINDS, COMMENT_KIND_COLORS, COMMENT_KIND_LABELS, MAX_COMMENT_LENGTH, groupByDay,
  type CommentInput, type CommentKind, type TaskComment,
} from '@/domain/comments/Comment'
import { activeMention, applyMention, splitMentions, suggestUsers, type MentionDraft, type MentionableUser } from '@/domain/mentions/Mention'
import { formatBR, todayISO } from '@/domain/schedules/dates'
const { tr, tl } = useI18n()

const props = defineProps<{ comments: TaskComment[]; loading?: boolean; saving?: boolean; error?: string; mentionUsers?: MentionableUser[] }>()
const emit = defineEmits<{
  add: [input: CommentInput]
  update: [id: string, input: CommentInput]
  remove: [id: string]
}>()

const kind = ref<CommentKind>('Daily')
const date = ref(todayISO())
const content = ref('')
const filter = ref<CommentKind | 'all'>('all')
const editingId = ref<string | null>(null)
const deletingId = ref<string | null>(null)

const visible = computed(() => (filter.value === 'all' ? props.comments : props.comments.filter((c) => c.kind === filter.value)))
const groups = computed(() => groupByDay(visible.value))
const counts = computed(() => {
  const c = {} as Record<CommentKind, number>
  for (const k of COMMENT_KINDS) c[k] = props.comments.filter((x) => x.kind === k).length
  return c
})
const canSubmit = computed(() => content.value.trim().length > 0 && content.value.length <= MAX_COMMENT_LENGTH && !props.saving)

function reset() { kind.value = 'Daily'; date.value = todayISO(); content.value = ''; editingId.value = null; draft.value = null }

// ---- menções (@usuário) ----
const textarea = ref<HTMLTextAreaElement | null>(null)
const draft = ref<MentionDraft | null>(null)
const highlighted = ref(0)
const users = computed(() => props.mentionUsers ?? [])
const suggestions = computed(() => (draft.value ? suggestUsers(users.value, draft.value.query) : []))
const listOpen = computed(() => suggestions.value.length > 0)

function trackMention() {
  const el = textarea.value
  draft.value = el ? activeMention(content.value, el.selectionStart ?? content.value.length) : null
  highlighted.value = 0
}

async function pick(user: MentionableUser) {
  const el = textarea.value
  if (!draft.value || !el) return
  const next = applyMention(content.value, draft.value, el.selectionStart ?? content.value.length, user.login)
  content.value = next.text
  draft.value = null
  await nextTick()
  el.focus()
  el.setSelectionRange(next.caret, next.caret)
}

function onKey(e: KeyboardEvent) {
  if (!listOpen.value) return
  const n = suggestions.value.length
  if (e.key === 'ArrowDown') { e.preventDefault(); highlighted.value = (highlighted.value + 1) % n }
  else if (e.key === 'ArrowUp') { e.preventDefault(); highlighted.value = (highlighted.value - 1 + n) % n }
  else if ((e.key === 'Enter' && !e.ctrlKey && !e.metaKey) || e.key === 'Tab') { e.preventDefault(); void pick(suggestions.value[highlighted.value]!) }
  else if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); draft.value = null }
}

const segments = (text: string) => splitMentions(text, users.value)
const nameOf = (login: string) => users.value.find((u) => u.login.toLowerCase() === login)?.name ?? login

function submit() {
  if (!canSubmit.value) return
  const input: CommentInput = { kind: kind.value, content: content.value, occurredOn: date.value || null }
  if (editingId.value) emit('update', editingId.value, input)
  else emit('add', input)
  reset()
}

function edit(c: TaskComment) {
  editingId.value = c.id
  kind.value = c.kind
  date.value = c.occurredOn
  content.value = c.content
  deletingId.value = null
}

const weekday = (iso: string) => {
  const [y, m, d] = iso.split('-').map(Number)
  return new Date(Date.UTC(y, m - 1, d)).toLocaleDateString(locale.value, { weekday: 'long', timeZone: 'UTC' })
}
const dayLabel = (iso: string) => (iso === todayISO() ? tl('Hoje') : weekday(iso))
const timeOf = (iso: string) => new Date(iso).toLocaleTimeString(locale.value, { hour: '2-digit', minute: '2-digit' })
const initials = (name: string) => name.split(/[\s._-]+/).filter(Boolean).slice(0, 2).map((p) => p[0]!.toUpperCase()).join('') || '?'
</script>

<template>
  <section class="cm" data-test="comments-panel">
    <header class="cm-head">
      <h3>
        <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M21 15a2 2 0 0 1-2 2H8l-5 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" /></svg>
        {{ tr('taskCommentsPanel.diarioDaTarefa') }}
      </h3>
      <span class="cm-count">{{ comments.length }} {{ comments.length === 1 ? 'registro' : 'registros' }}</span>
    </header>
    <p class="cm-help">{{ tr('taskCommentsPanel.registreOQueAconteceuDailys') }}</p>

    <form class="cm-form" :class="{ 'is-editing': editingId }" @submit.prevent="submit">
      <p v-if="editingId" class="cm-editing">{{ tr('taskCommentsPanel.editandoRegistro') }} <button type="button" @click="reset">{{ tr('taskCommentsPanel.cancelar') }}</button></p>
      <div class="cm-kinds" role="radiogroup" :aria-label="tr('taskCommentsPanel.tipoDeRegistro')">
        <button v-for="k in COMMENT_KINDS" :key="k" type="button" role="radio" :aria-checked="kind === k" class="cm-kind" :class="{ on: kind === k }" :style="{ '--kc': COMMENT_KIND_COLORS[k] }" :data-test="`kind-${k}`" @click="kind = k">
          <i />{{ COMMENT_KIND_LABELS[k] }}
        </button>
      </div>
      <div class="cm-field">
        <textarea ref="textarea" v-model="content" class="app-field-input cm-text" rows="3" data-test="comment-text" :maxlength="MAX_COMMENT_LENGTH" :aria-label="tr('taskCommentsPanel.comentario')" aria-autocomplete="list" :aria-expanded="listOpen" :placeholder="tr('taskCommentsPanel.oQueFoiDiscutidoOu')" @input="trackMention" @click="trackMention" @keyup="(e) => { if (e.key === 'ArrowLeft' || e.key === 'ArrowRight' || e.key === 'Home' || e.key === 'End') trackMention() }" @blur="draft = null" @keydown="onKey" @keydown.ctrl.enter.prevent="submit" @keydown.meta.enter.prevent="submit" />
        <ul v-if="listOpen" class="cm-mentions" role="listbox" :aria-label="tr('taskCommentsPanel.mencionarUsuario')" data-test="mention-list">
          <li v-for="(u, i) in suggestions" :key="u.login" role="option" :aria-selected="i === highlighted" class="cm-mention-opt" :class="{ on: i === highlighted }" data-test="mention-option" @mousedown.prevent="pick(u)" @mouseenter="highlighted = i">
            <span class="cm-mention-av">{{ initials(u.name) }}</span><b>{{ u.name }}</b><small>@{{ u.login }}</small><em v-if="u.kind === 'Member'" class="cm-mention-mail" :title="tr('taskCommentsPanel.naoTemAcessoAoSistema')">{{ tr('taskCommentsPanel.eMail') }}</em>
          </li>
        </ul>
      </div>
      <div class="cm-actions">
        <label class="cm-date"><span>{{ tr('taskCommentsPanel.dataDoFato') }}</span><input v-model="date" class="app-field-input" type="date" data-test="comment-date" :max="todayISO()" /></label>
        <span class="cm-chars" :class="{ warn: content.length > MAX_COMMENT_LENGTH * 0.9 }">{{ content.length }}/{{ MAX_COMMENT_LENGTH }}</span>
        <span class="cm-grow" />
        <button type="submit" class="cm-submit" data-test="comment-submit" :disabled="!canSubmit">{{ saving ? tl('Salvando...') : editingId ? tl('Salvar alteração') : tl('Registrar') }}</button>
      </div>
      <p v-if="error" class="cm-error" role="alert" data-test="comment-error">{{ error }}</p>
    </form>

    <div v-if="comments.length" class="cm-filters" role="group" :aria-label="tr('taskCommentsPanel.filtrarRegistros')">
      <button type="button" :class="{ on: filter === 'all' }" @click="filter = 'all'">{{ tr('taskCommentsPanel.todos') }} <b>{{ comments.length }}</b></button>
      <button v-for="k in COMMENT_KINDS.filter((x) => counts[x])" :key="k" type="button" :class="{ on: filter === k }" :style="{ '--kc': COMMENT_KIND_COLORS[k] }" @click="filter = filter === k ? 'all' : k">{{ COMMENT_KIND_LABELS[k] }} <b>{{ counts[k] }}</b></button>
    </div>

    <p v-if="loading" class="cm-empty">{{ tr('taskCommentsPanel.carregandoDiario') }}</p>
    <p v-else-if="!comments.length" class="cm-empty" data-test="comments-empty">{{ tr('taskCommentsPanel.nenhumRegistroAindaUseO') }}</p>
    <p v-else-if="!visible.length" class="cm-empty">{{ tr('taskCommentsPanel.nenhumRegistroDesteTipo') }}</p>

    <ol v-else class="cm-timeline" data-test="comment-list">
      <li v-for="g in groups" :key="g.date" class="cm-day">
        <div class="cm-day-head"><b>{{ dayLabel(g.date) }}</b><span>{{ formatBR(g.date) }}</span></div>
        <ul>
          <li v-for="c in g.items" :key="c.id" class="cm-item" :class="{ editing: c.id === editingId }" :style="{ '--kc': COMMENT_KIND_COLORS[c.kind] }" data-test="comment-item">
            <span class="cm-avatar" :title="c.createdBy">{{ initials(c.createdBy) }}</span>
            <div class="cm-card">
              <div class="cm-meta">
                <span class="cm-tag">{{ COMMENT_KIND_LABELS[c.kind] }}</span>
                <b>{{ c.createdBy }}</b>
                <span class="cm-time">{{ tr('taskCommentsPanel.registradoAsN', { n: timeOf(c.createdAt) }) }}</span>
                <span v-if="c.editedAt" class="cm-edited" :title="tr('taskCommentsPanel.editadoEmN', { n: formatBR(c.editedAt.slice(0, 10)) })">{{ tr('taskCommentsPanel.editado') }}</span>
                <span class="cm-grow" />
                <template v-if="deletingId === c.id">
                  <span class="cm-confirm">{{ tr('common.excluir2') }}</span>
                  <button type="button" class="cm-ico cm-ico--danger" data-test="comment-delete-confirm" @click="emit('remove', c.id); deletingId = null">{{ tr('common.sim') }}</button>
                  <button type="button" class="cm-ico" @click="deletingId = null">{{ tr('common.nao') }}</button>
                </template>
                <template v-else>
                  <button type="button" class="cm-ico" :title="tr('common.editar')" :aria-label="tr('common.editar')" data-test="comment-edit" @click="edit(c)"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z" /></svg></button>
                  <button type="button" class="cm-ico cm-ico--danger" :title="tr('common.excluir')" :aria-label="tr('common.excluir')" data-test="comment-delete" @click="deletingId = c.id"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg></button>
                </template>
              </div>
              <p class="cm-body"><template v-for="(seg, i) in segments(c.content)" :key="i"><mark v-if="seg.login" class="cm-mention" :title="nameOf(seg.login)" data-test="mention">{{ seg.text }}</mark><template v-else>{{ seg.text }}</template></template></p>
            </div>
          </li>
        </ul>
      </li>
    </ol>
  </section>
</template>

<style scoped>
.cm { display: flex; flex-direction: column; gap: 0.8rem; }
.cm-head { display: flex; align-items: center; gap: 0.6rem; }
.cm-head h3 { display: flex; align-items: center; gap: 0.5rem; margin: 0; font-size: var(--fs-sm); font-weight: 800; letter-spacing: 0.02em; color: var(--c-primary); }
.cm-head h3 svg { padding: 0.3rem; box-sizing: content-box; background: var(--c-primary-50); border-radius: 8px; }
.cm-count { margin-left: auto; padding: 0.1rem 0.65rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: var(--radius-pill); }
.cm-help { margin: -0.3rem 0 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.cm-grow { flex: 1; }

.cm-form { display: flex; flex-direction: column; gap: 0.6rem; padding: 0.85rem; background: linear-gradient(160deg, var(--c-primary-50), var(--c-surface-2)); border: 1px solid var(--c-primary-200); border-radius: var(--radius-md); }
.cm-form.is-editing { border-color: var(--c-accent-amber); background: var(--t-warn-bg); }
.cm-editing { margin: 0; font-size: var(--fs-xs); font-weight: 700; color: var(--t-warn-fg); }
.cm-editing button { padding: 0; font: inherit; color: inherit; text-decoration: underline; cursor: pointer; background: none; border: 0; }
.cm-kinds { display: flex; flex-wrap: wrap; gap: 0.35rem; }
.cm-kind { --kc: #6e3f75; display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.25rem 0.7rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.cm-kind i { width: 0.5rem; height: 0.5rem; background: var(--kc); border-radius: 50%; }
.cm-kind:hover { border-color: var(--kc); color: var(--kc); }
.cm-kind.on { color: #fff; background: var(--kc); border-color: var(--kc); box-shadow: 0 6px 12px -6px var(--kc); }
.cm-kind.on i { background: #fff; }
.cm-field { position: relative; }
.cm-field .cm-text { width: 100%; box-sizing: border-box; }
.cm-mentions { position: absolute; z-index: 5; left: 0; right: 0; top: calc(100% + 4px); max-height: 14rem; margin: 0; padding: 0.25rem; overflow-y: auto; list-style: none; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-md); box-shadow: var(--shadow-md, 0 12px 28px -12px #00000055); }
.cm-mention-opt { display: flex; align-items: center; gap: 0.55rem; padding: 0.35rem 0.55rem; font-size: var(--fs-sm); cursor: pointer; border-radius: var(--radius-sm); }
.cm-mention-opt.on { background: var(--c-primary-50); }
.cm-mention-opt small { color: var(--c-text-faint); }
.cm-mention-mail { margin-left: auto; padding: 0 0.45rem; font-size: var(--fs-xs); font-style: normal; font-weight: 700; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: var(--radius-pill); }
.cm-mention-av { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.5rem; height: 1.5rem; font-size: 0.6rem; font-weight: 800; color: #fff; background: var(--c-primary); border-radius: 50%; }
.cm-mention { padding: 0 0.25rem; font-weight: 700; color: var(--c-primary); background: var(--c-primary-50); border-radius: 4px; }
.cm-text { resize: vertical; min-height: 4.5rem; background: var(--c-surface); }
.cm-actions { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 0.75rem; }
.cm-date { display: flex; flex-direction: column; gap: 0.2rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); }
.cm-date .app-field-input { padding: 0.35rem 0.6rem; }
.cm-chars { font-size: var(--fs-xs); font-variant-numeric: tabular-nums; color: var(--c-text-faint); }
.cm-chars.warn { color: var(--c-danger); }
.cm-submit { padding: 0.5rem 1.3rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: #fff; cursor: pointer; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border: 0; border-radius: var(--radius-pill); box-shadow: 0 8px 16px -8px #6e3f75b0; transition: all var(--dur-1) var(--ease); }
.cm-submit:hover:not(:disabled) { filter: brightness(1.08); transform: translateY(-1px); }
.cm-submit:disabled { cursor: not-allowed; opacity: 0.45; box-shadow: none; }
.cm-error { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }

.cm-filters { display: flex; flex-wrap: wrap; gap: 0.35rem; }
.cm-filters button { --kc: var(--c-primary); padding: 0.2rem 0.65rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); }
.cm-filters button:hover { color: var(--kc); border-color: var(--kc); }
.cm-filters button.on { color: #fff; background: var(--kc); border-color: var(--kc); }
.cm-filters b { margin-left: 0.15rem; }
.cm-empty { margin: 0; padding: 1.2rem 0.5rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); }

.cm-timeline, .cm-day ul { margin: 0; padding: 0; list-style: none; }
.cm-timeline { display: flex; flex-direction: column; gap: 1rem; max-height: 26rem; padding-right: 0.25rem; overflow-y: auto; }
.cm-day-head { display: flex; align-items: baseline; gap: 0.5rem; margin-bottom: 0.5rem; font-size: var(--fs-sm); }
.cm-day-head b { text-transform: capitalize; color: var(--c-ink); }
.cm-day-head span { font-size: var(--fs-xs); color: var(--c-text-faint); }
.cm-day ul { position: relative; display: flex; flex-direction: column; gap: 0.6rem; }
.cm-day ul::before { content: ''; position: absolute; top: 0.4rem; bottom: 0.4rem; left: 0.95rem; width: 2px; background: linear-gradient(180deg, var(--c-border-strong), transparent); }
.cm-item { position: relative; display: flex; gap: 0.7rem; animation: cm-in 0.25s var(--ease); }
@keyframes cm-in { from { opacity: 0; transform: translateY(6px); } to { opacity: 1; transform: none; } }
.cm-avatar { z-index: 1; display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2rem; height: 2rem; font-size: 0.68rem; font-weight: 800; color: #fff; background: var(--kc); border: 2px solid var(--c-surface); border-radius: 50%; box-shadow: 0 4px 10px -4px var(--kc); }
.cm-card { flex: 1; min-width: 0; padding: 0.6rem 0.8rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-left: 3px solid var(--kc); border-radius: 12px; transition: border-color var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease); }
.cm-item:hover .cm-card { border-color: color-mix(in srgb, var(--kc) 45%, var(--c-border)); box-shadow: var(--shadow-sm); }
.cm-item.editing .cm-card { box-shadow: 0 0 0 2px var(--c-accent-amber); }
.cm-meta { display: flex; flex-wrap: wrap; align-items: center; gap: 0.2rem 0.55rem; font-size: var(--fs-xs); }
.cm-tag { padding: 0.05rem 0.55rem; font-weight: 800; color: var(--kc); background: color-mix(in srgb, var(--kc) 13%, transparent); border-radius: var(--radius-pill); }
.cm-meta b { color: var(--c-ink); }
.cm-time, .cm-edited { color: var(--c-text-faint); }
.cm-edited { font-style: italic; }
.cm-confirm { font-weight: 700; color: var(--c-danger); }
.cm-ico { display: inline-flex; align-items: center; justify-content: center; min-width: 1.6rem; height: 1.6rem; padding: 0 0.4rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: none; border: 0; border-radius: var(--radius-sm); opacity: 0.6; transition: all var(--dur-1) var(--ease); }
.cm-item:hover .cm-ico, .cm-ico:focus-visible { opacity: 1; }
.cm-ico:hover { color: var(--c-primary); background: var(--c-primary-50); }
.cm-ico--danger:hover { color: var(--c-danger); background: var(--c-danger-bg); }
.cm-body { margin: 0.35rem 0 0; font-size: var(--fs-sm); line-height: 1.55; white-space: pre-wrap; overflow-wrap: anywhere; color: var(--c-text); }
@media (prefers-reduced-motion: reduce) { .cm-item { animation: none; } }
</style>
