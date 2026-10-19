<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, nextTick, onBeforeUnmount, ref } from 'vue'
import { formatCurrency, joinResourceNames, splitResourceNames, type Resource } from '@/domain/resources/Resource'
const { tr, trn, tl } = useI18n()

const props = defineProps<{ modelValue: string; options: Resource[]; disabled?: boolean; quickCreate?: (name: string) => Promise<Resource> }>()
const emit = defineEmits<{ commit: [value: string]; manage: [] }>()

const open = ref(false)
const selected = ref<string[]>([])
const query = ref('')
/** Nomes digitados neste painel que ainda não existem no cadastro: são cadastrados ao salvar a tarefa. */
const typed = ref<string[]>([])
const creating = ref(false)
const notice = ref('')
const problem = ref('')
const btn = ref<HTMLElement>()
const search = ref<HTMLInputElement>()
const pos = ref({ left: 0, top: 0, width: 360 })

const key = (n: string) => n.toLowerCase()
const norm = (s: string) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase()
const isOn = (name: string) => selected.value.some((n) => key(n) === key(name))
const findOption = (name: string) => props.options.find((o) => key(o.name) === key(name))

/** Nomes já na tarefa (ou digitados agora) que não estão no cadastro. */
const pending = computed(() => [...splitResourceNames(props.modelValue), ...typed.value]
  .filter((n, i, all) => !findOption(n) && all.findIndex((m) => key(m) === key(n)) === i))

const q = computed(() => norm(query.value.trim()))
const matches = computed(() => (q.value ? props.options.filter((o) => norm(`${o.name} ${o.role}`).includes(q.value)) : props.options))
const matchedPending = computed(() => pending.value.filter((n) => !q.value || norm(n).includes(q.value)))
const canCreate = computed(() => {
  const t = query.value.trim()
  return !!t && t.length <= 100 && !/[,;]/.test(t) && !findOption(t) && !pending.value.some((n) => key(n) === key(t))
})

const initials = (name: string) => name.split(/\s+/).filter(Boolean).slice(0, 2).map((w) => w[0]!.toUpperCase()).join('')
const hue = (name: string) => [...name].reduce((h, c) => (h * 31 + c.charCodeAt(0)) % 360, 7)
const avatarStyle = (name: string) => ({ background: `linear-gradient(135deg, hsl(${hue(name)} 45% 58%), hsl(${(hue(name) + 40) % 360} 50% 42%))` })

function show() {
  if (props.disabled) return
  selected.value = splitResourceNames(props.modelValue)
  typed.value = []
  query.value = ''
  notice.value = ''
  problem.value = ''
  const r = btn.value!.getBoundingClientRect()
  const width = 360
  const below = window.innerHeight - r.bottom
  pos.value = {
    left: Math.max(8, Math.min(r.left, window.innerWidth - width - 8)),
    top: below > 420 ? r.bottom + 6 : Math.max(8, r.top - 426),
    width: Math.min(width, window.innerWidth - 16),
  }
  open.value = true
  window.addEventListener('keydown', onKey)
  void nextTick(() => search.value?.focus())
}

function toggle(name: string) {
  selected.value = isOn(name) ? selected.value.filter((n) => key(n) !== key(name)) : [...selected.value, name]
}

/**
 * Cria (ou apenas marca, se já existir) cada nome informado; vários podem vir separados por vírgula ou ponto e vírgula.
 * Com cadastro rápido disponível o recurso é cadastrado na hora; sem ele, é cadastrado quando a tarefa é salva.
 */
async function addNames(text: string) {
  problem.value = ''
  notice.value = ''
  const created: string[] = []
  creating.value = true
  try {
    for (const name of splitResourceNames(text)) {
      if (name.length > 100) { problem.value = tl('O nome deve ter no máximo 100 caracteres.'); continue }
      const known = findOption(name)
      let label = known?.name ?? typed.value.find((n) => key(n) === key(name))
      if (!label) {
        if (props.quickCreate) {
          try { label = (await props.quickCreate(name)).name; created.push(label) }
          catch (e) { problem.value = e instanceof Error ? e.message : tl('Não foi possível cadastrar o recurso.'); continue }
        } else { typed.value.push(name); label = name }
      }
      if (!isOn(label)) selected.value = [...selected.value, label]
    }
  } finally { creating.value = false }
  if (created.length) notice.value = trn('resourcePicker.registered', created.length, { names: created.join(', ') })
  query.value = ''
}

/** Enter: nome exato marca o existente; busca com resultado marca o primeiro; sem resultado cadastra o texto. */
function onEnter() {
  const t = query.value.trim()
  if (!t) return
  if (/[,;]/.test(t)) return void addNames(t)
  const exact = findOption(t) ?? pending.value.find((n) => key(n) === key(t))
  if (exact) { toggleByName(typeof exact === 'string' ? exact : exact.name); query.value = ''; return }
  const first = matches.value[0]?.name ?? matchedPending.value[0]
  if (first) { toggleByName(first); query.value = ''; return }
  void addNames(t)
}
const toggleByName = (n: string) => toggle(n)

function close() {
  if (!open.value) return
  open.value = false
  window.removeEventListener('keydown', onKey)
  const next = joinResourceNames(selected.value)
  if (next !== joinResourceNames(splitResourceNames(props.modelValue))) emit('commit', next)
}
const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') close() }
onBeforeUnmount(() => window.removeEventListener('keydown', onKey))
</script>

<template>
  <div class="rp">
    <button ref="btn" type="button" class="rp-btn" :class="{ 'is-empty': !modelValue }" :disabled="disabled" :title="modelValue || tl('Vincular recursos do projeto')" data-test="resource-picker" @click.stop="show">
      <span class="rp-text">{{ modelValue || tl('Vincular...') }}</span>
    </button>
    <Teleport to="body">
      <div v-if="open" class="rp-backdrop" @click="close" />
      <div v-if="open" class="rp-pop" :style="{ left: `${pos.left}px`, top: `${pos.top}px`, width: `${pos.width}px` }" role="dialog" :aria-label="tr('resourcePicker.selecionarRecursos')" data-test="resource-popover">
        <header class="rp-head">
          <span class="rp-title">{{ tr('resourcePicker.recursosDaTarefa') }}</span>
          <span class="rp-count" data-test="resource-count">{{ tr('resourcePicker.lengthSelecionadoN', { length: selected.length, n: selected.length === 1 ? '' : 's' }) }}</span>
        </header>

        <div class="rp-search">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="11" cy="11" r="7" /><path d="m20 20-3.5-3.5" /></svg>
          <input ref="search" v-model="query" class="rp-input" type="text" maxlength="100" :placeholder="tr('resourcePicker.buscarOuDigitarUmNovo')" :aria-label="tr('resourcePicker.buscarRecurso')" data-test="resource-new" @keydown.enter.prevent="onEnter" />
          <button v-if="query" type="button" class="rp-clear" :aria-label="tr('resourcePicker.limparBusca')" @click="query = ''; search?.focus()">
            <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
          </button>
        </div>

        <div v-if="selected.length" class="rp-chips" data-test="resource-chips">
          <button v-for="n in selected" :key="n" type="button" class="rp-chip" :title="`Remover ${n}`" @click="toggle(n)">{{ n }}<svg width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.2" stroke-linecap="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg></button>
        </div>

        <div class="rp-list">
          <button v-if="canCreate" type="button" class="rp-create" :disabled="creating" data-test="resource-new-add" @click="addNames(query)">
            <span class="rp-plus">+</span>
            <span class="rp-create-text">{{ tr('resourcePicker.cadastrarEVincular') }} <strong>“{{ query.trim() }}”</strong><small>{{ creating ? tl('Cadastrando...') : tl('Cadastro rápido — pressione Enter') }}</small></span>
          </button>
          <p v-if="problem" class="rp-msg rp-msg--erro" role="alert" data-test="resource-problem">{{ problem }}</p>
          <p v-if="notice" class="rp-msg rp-msg--ok" role="status" data-test="resource-notice">{{ notice }}</p>

          <label v-for="o in matches" :key="o.id" class="rp-item" :class="{ 'is-on': isOn(o.name) }" data-test="resource-option">
            <input class="rp-check" type="checkbox" :checked="isOn(o.name)" @change="toggle(o.name)" />
            <span class="rp-avatar" :style="avatarStyle(o.name)" aria-hidden="true">{{ initials(o.name) }}</span>
            <span class="rp-info"><span class="rp-name">{{ o.name }}</span><small class="rp-role">{{ o.role || tl('Sem função') }}</small></span>
            <span class="rp-rate" :class="{ 'is-zero': !o.hourlyRate }">{{ o.hourlyRate ? `${formatCurrency(o.hourlyRate)}/h` : tl('sem valor') }}</span>
            <span class="rp-tick" aria-hidden="true"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.4" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12 5 5L20 7" /></svg></span>
          </label>

          <label v-for="n in matchedPending" :key="`n-${n}`" class="rp-item rp-item--new" :class="{ 'is-on': isOn(n) }" data-test="resource-orphan">
            <input class="rp-check" type="checkbox" :checked="isOn(n)" @change="toggle(n)" />
            <span class="rp-avatar" :style="avatarStyle(n)" aria-hidden="true">{{ initials(n) }}</span>
            <span class="rp-info"><span class="rp-name">{{ n }}</span><small class="rp-role">{{ tr('resourcePicker.novoRecurso') }}</small></span>
            <span class="rp-rate is-new">{{ tr('resourcePicker.seraCadastrado') }}</span>
            <span class="rp-tick" aria-hidden="true"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.4" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12 5 5L20 7" /></svg></span>
          </label>

          <p v-if="!options.length && !pending.length && !query" class="rp-empty">{{ tr('resourcePicker.nenhumRecursoCadastradoNesteProjeto') }}<br /><small>{{ tr('resourcePicker.digiteUmNomeAcimaPara') }}</small></p>
          <p v-else-if="q && !matches.length && !matchedPending.length && !canCreate" class="rp-empty">{{ tr('resourcePicker.nenhumRecursoEncontrado') }}</p>
        </div>

        <footer class="rp-foot">
          <button type="button" class="rp-link" data-test="manage-resources" @click="emit('manage')">{{ tr('resourcePicker.gerenciarRecursos') }}</button>
          <span class="rp-grow" />
          <button v-if="selected.length" type="button" class="rp-link rp-link--muted" data-test="resource-clear" @click="selected = []">{{ tr('common.limpar') }}</button>
          <button type="button" class="rp-done" data-test="resource-done" @click="close">{{ tr('common.concluir') }}</button>
        </footer>
      </div>
    </Teleport>
  </div>
</template>

<style scoped>
.rp { min-width: 0; }
.rp-btn { box-sizing: border-box; display: block; width: 100%; height: 30px; padding: 0 0.4rem; font: inherit; font-size: var(--fs-sm); text-align: left; color: var(--c-text); cursor: pointer; background: transparent; border: 1px solid transparent; border-radius: var(--radius-sm); }
.rp-btn:hover:not(:disabled) { background-color: var(--c-surface); border-color: var(--c-primary-200); }
.rp-btn:focus-visible { outline: none; border-color: var(--c-primary); box-shadow: var(--ring); }
.rp-btn.is-empty { color: var(--c-text-faint); }
.rp-text { display: block; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }

.rp-backdrop { position: fixed; inset: 0; z-index: 59; }
.rp-pop { position: fixed; z-index: 60; display: flex; flex-direction: column; box-sizing: border-box; max-height: 26rem; overflow: hidden; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 16px; box-shadow: 0 24px 48px -16px #15151566, 0 0 0 1px #6e3f7514; animation: rp-in 0.14s ease-out; }
@keyframes rp-in { from { opacity: 0; transform: translateY(-6px) scale(0.98); } to { opacity: 1; transform: none; } }
@media (prefers-reduced-motion: reduce) { .rp-pop { animation: none; } }

.rp-head { display: flex; align-items: center; justify-content: space-between; padding: 0.8rem 1rem 0.6rem; color: #fff; background: linear-gradient(135deg, #5a2f66, #8a52a3 70%, #d6b98c); }
.rp-title { font-size: var(--fs-sm); font-weight: 800; letter-spacing: 0.01em; }
.rp-count { padding: 0.15rem 0.6rem; font-size: 0.7rem; font-weight: 700; background: #ffffff2e; border-radius: var(--radius-pill); }

.rp-search { position: relative; display: flex; align-items: center; margin: 0.75rem 0.75rem 0.5rem; color: var(--c-text-faint); background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: 12px; transition: border-color 0.15s, box-shadow 0.15s; }
.rp-search:focus-within { color: var(--c-primary); background: var(--c-surface); border-color: var(--c-primary); box-shadow: var(--ring); }
.rp-search > svg { flex: none; margin-left: 0.7rem; }
.rp-input { flex: 1; min-width: 0; height: 2.4rem; padding: 0 0.6rem; font: inherit; font-size: var(--fs-sm); color: var(--c-text); background: transparent; border: none; outline: none; }
.rp-clear { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.4rem; height: 1.4rem; margin-right: 0.5rem; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface-3); border: none; border-radius: 50%; }
.rp-clear:hover { color: var(--c-ink); }

.rp-chips { display: flex; flex-wrap: wrap; gap: 0.35rem; max-height: 4.4rem; padding: 0 0.75rem 0.5rem; overflow-y: auto; }
.rp-chip { display: inline-flex; align-items: center; gap: 0.35rem; padding: 0.2rem 0.55rem; font: inherit; font-size: 0.72rem; font-weight: 700; color: var(--c-primary-600); cursor: pointer; background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); }
.rp-chip:hover { color: var(--t-bad-fg); background: var(--t-bad-bg); border-color: var(--t-bad-bd); }

.rp-list { display: flex; flex: 1; flex-direction: column; gap: 2px; min-height: 4rem; padding: 0.25rem 0.5rem; overflow-y: auto; }
.rp-item { position: relative; display: flex; align-items: center; gap: 0.7rem; padding: 0.5rem 0.55rem; cursor: pointer; border: 1px solid transparent; border-radius: 12px; transition: background-color 0.12s, border-color 0.12s; }
.rp-item:hover { background-color: var(--c-surface-2); }
.rp-item.is-on { background-color: var(--c-primary-50); border-color: var(--c-primary-200); }
.rp-item:focus-within { box-shadow: var(--ring); }
.rp-check { position: absolute; opacity: 0; pointer-events: none; }
.rp-avatar { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; font-size: 0.72rem; font-weight: 800; color: #fff; border-radius: 50%; box-shadow: 0 4px 10px -4px #15151566; }
.rp-info { display: flex; flex: 1; flex-direction: column; min-width: 0; line-height: 1.25; }
.rp-name { overflow: hidden; font-size: var(--fs-sm); font-weight: 700; text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.rp-role { overflow: hidden; font-size: 0.72rem; text-overflow: ellipsis; white-space: nowrap; color: var(--c-text-muted); }
.rp-rate { flex: none; padding: 0.15rem 0.5rem; font-size: 0.68rem; font-weight: 700; font-variant-numeric: tabular-nums; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: var(--radius-pill); }
.rp-rate.is-zero { color: var(--t-warn-fg); background: var(--t-warn-bg); }
.rp-rate.is-new { color: var(--c-primary-600); background: var(--c-primary-50); }
.rp-tick { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.3rem; height: 1.3rem; color: transparent; border: 1.5px solid var(--c-border-strong); border-radius: 50%; transition: all 0.12s; }
.rp-item.is-on .rp-tick { color: #fff; background: var(--c-primary); border-color: var(--c-primary); }
.rp-item--new .rp-avatar { outline: 2px dashed var(--c-primary-200); outline-offset: 2px; }

.rp-create { display: flex; align-items: center; gap: 0.7rem; padding: 0.55rem; font: inherit; font-size: var(--fs-sm); text-align: left; color: var(--c-primary-600); cursor: pointer; background: linear-gradient(90deg, var(--c-primary-50), transparent); border: 1px dashed var(--c-primary-200); border-radius: 12px; }
.rp-create:hover { border-color: var(--c-primary); }
.rp-create strong { color: var(--c-ink); }
.rp-create:disabled { cursor: progress; opacity: 0.7; }
.rp-create-text { display: flex; flex-direction: column; line-height: 1.25; }
.rp-create-text small { font-size: 0.7rem; color: var(--c-text-muted); }
.rp-msg { margin: 0.2rem 0.1rem; padding: 0.45rem 0.7rem; font-size: 0.74rem; font-weight: 600; border-radius: 10px; }
.rp-msg--erro { color: var(--c-danger); background: var(--c-danger-bg); }
.rp-msg--ok { color: var(--c-success); background: var(--c-success-bg); }
.rp-plus { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; font-size: 1.2rem; font-weight: 700; color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border-radius: 50%; }

.rp-empty { margin: 0; padding: 1.4rem 1rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); }
.rp-empty small { color: var(--c-text-faint); }

.rp-foot { display: flex; align-items: center; gap: 0.6rem; padding: 0.6rem 0.75rem; background: var(--c-surface-2); border-top: 1px solid var(--c-border); }
.rp-grow { flex: 1; }
.rp-link { padding: 0.25rem 0.1rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); cursor: pointer; background: none; border: none; }
.rp-link:hover { text-decoration: underline; }
.rp-link--muted { color: var(--c-text-muted); }
.rp-done { padding: 0.4rem 1rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: #fff; cursor: pointer; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border: none; border-radius: var(--radius-pill); box-shadow: 0 8px 16px -8px #6e3f75b0; }
.rp-done:hover { filter: brightness(1.08); }
</style>
