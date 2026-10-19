<script setup lang="ts">
import { useI18n } from '../i18n'
import { nextTick, onBeforeUnmount, ref } from 'vue'
const { tr, tl } = useI18n()

export type ProjectView = 'cronograma' | 'board' | 'dashboard' | 'recursos' | 'custos' | 'notificacoes' | 'configuracoes' | 'acompanhamento/atualizacoes'

const props = defineProps<{ name: string; type?: string }>()
const emit = defineEmits<{ go: [view: ProjectView] }>()

interface Item { view: ProjectView; title: string; desc: string; color: string; test: string; paths: string[] }
interface Group { title: string; items: Item[] }

const GROUPS: Group[] = [
  {
    title: tl('Acompanhamento'),
    items: [
      { view: 'cronograma', title: tl('Cronograma'), desc: tl('Tarefas, datas e dependências'), color: '#6e3f75', test: 'schedule-project', paths: ['M3 5h8', 'M7 12h10', 'M13 19h8', 'M3 3v18'] },
      { view: 'board', title: 'Board', desc: tl('Quadro Kanban das tarefas'), color: '#0e7490', test: 'board-project', paths: ['M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z', 'M9 3v18', 'M15 3v18'] },
      { view: 'dashboard', title: 'Dashboard', desc: tl('Saúde, prazos, custo e retorno'), color: '#e05a2b', test: 'dashboard-project', paths: ['M4 20V10', 'M10 20V4', 'M16 20v-7', 'M22 20H2'] },
    ],
  },
  {
    title: tl('Financeiro'),
    items: [
      { view: 'recursos', title: tl('Recursos'), desc: tl('Equipe e valor por hora'), color: '#3f5fae', test: 'resources-project', paths: ['M12 2 2 7l10 5 10-5-10-5z', 'm2 17 10 5 10-5', 'm2 12 10 5 10-5'] },
      { view: 'custos', title: tl('Custos'), desc: 'Capex, Opex, fixos e variáveis', color: '#1f8f5f', test: 'expenses-project', paths: ['M12 1v22', 'M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6'] },
    ],
  },
  {
    title: tl('Comunicação'),
    items: [
      { view: 'notificacoes', title: tl('Notificações'), desc: tl('Grupos de signatários e avisos por e-mail'), color: '#c9810f', test: 'notifications-project', paths: ['M18 8a6 6 0 0 0-12 0c0 7-3 9-3 9h18s-3-2-3-9', 'M13.7 21a2 2 0 0 1-3.4 0'] },
    ],
  },
]

/** Fica por último, depois de Análise. */
const SETTINGS_GROUP: Group = {
  title: tl('Configuração'),
  items: [
    { view: 'configuracoes', title: tl('Configuração'), desc: tl('Notificações e alertas deste projeto'), color: '#5a6b7b', test: 'settings-project', paths: ['M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6z', 'M19.4 13.5a7.6 7.6 0 0 0 0-3l2-1.4-2-3.4-2.3.9a7.4 7.4 0 0 0-2.6-1.5L14 2.5h-4l-.5 2.6a7.4 7.4 0 0 0-2.6 1.5l-2.3-.9-2 3.4 2 1.4a7.6 7.6 0 0 0 0 3l-2 1.4 2 3.4 2.3-.9c.76.66 1.64 1.17 2.6 1.5l.5 2.6h4l.5-2.6a7.4 7.4 0 0 0 2.6-1.5l2.3.9 2-3.4-2-1.4z'] },
  ],
}

const FOLLOW_UP = [
  { view: 'acompanhamento/atualizacoes' as const, title: tl('Atualizações do projeto'), desc: tl('Última atualização e atividades paradas'), test: 'project-updates' },
]
const followUpOpen = ref(false)

const open = ref(false)
const trigger = ref<HTMLElement>()
const panel = ref<HTMLElement>()
const pos = ref({ left: 0, top: 0, maxHeight: 0 })
const W = 304

const initials = () => props.name.split(/\s+/).filter(Boolean).slice(0, 2).map((w) => w[0]!.toUpperCase()).join('')

function show() {
  const r = trigger.value!.getBoundingClientRect()
  const below = window.innerHeight - r.bottom
  const top = below > 600 ? r.bottom + 8 : Math.max(8, r.top - 8 - 580)
  pos.value = {
    left: Math.max(8, Math.min(r.right - W, window.innerWidth - W - 8)),
    top,
    maxHeight: Math.max(240, window.innerHeight - top - 8),
  }
  followUpOpen.value = false
  open.value = true
  window.addEventListener('keydown', onKey)
  void nextTick(() => panel.value?.querySelector<HTMLElement>('.pm-item')?.focus())
}

function close(restoreFocus = false) {
  if (!open.value) return
  open.value = false
  window.removeEventListener('keydown', onKey)
  if (restoreFocus) trigger.value?.focus()
}

function toggleFollowUp() {
  followUpOpen.value = !followUpOpen.value
  if (followUpOpen.value) void nextTick(() => panel.value?.querySelector('[data-test=followup-submenu]')?.scrollIntoView?.({ block: 'nearest' }))
}

function pick(view: ProjectView) {
  close()
  emit('go', view)
}

function onKey(e: KeyboardEvent) {
  if (e.key === 'Escape') return close(true)
  if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return
  const items = [...(panel.value?.querySelectorAll<HTMLElement>('.pm-item') ?? [])]
  if (!items.length) return
  e.preventDefault()
  const i = items.indexOf(document.activeElement as HTMLElement)
  items[(i + (e.key === 'ArrowDown' ? 1 : -1) + items.length) % items.length].focus()
}

onBeforeUnmount(() => window.removeEventListener('keydown', onKey))
</script>

<template>
  <button ref="trigger" type="button" class="row-action-btn row-action-btn--menu" :class="{ 'is-open': open }" :title="tr('projectMenu.menu')" aria-haspopup="menu" :aria-expanded="open" data-test="menu-project" @click.stop="open ? close() : show()">
    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="3" width="7" height="7" rx="1.5" /><rect x="14" y="3" width="7" height="7" rx="1.5" /><rect x="3" y="14" width="7" height="7" rx="1.5" /><rect x="14" y="14" width="7" height="7" rx="1.5" /></svg>
  </button>
  <Teleport to="body">
    <div v-if="open" class="pm-backdrop" @click="close()" />
    <div v-if="open" ref="panel" class="pm" role="menu" :aria-label="tr('projectMenu.menuDoProjetoName', { name })" :style="{ left: `${pos.left}px`, top: `${pos.top}px`, width: `${W}px`, maxHeight: `${pos.maxHeight}px` }" data-test="project-menu">
      <header class="pm-head">
        <span class="pm-avatar" aria-hidden="true">{{ initials() }}</span>
        <span class="pm-id"><small>{{ tr('common.projeto') }}</small><b :title="name" data-test="project-menu-name">{{ name }}</b></span>
      </header>
      <div class="pm-body">
      <section v-for="g in GROUPS" :key="g.title" class="pm-group">
        <h4>{{ g.title }}</h4>
        <button v-for="it in g.items" :key="it.view" type="button" role="menuitem" class="pm-item" :style="{ '--ic': it.color }" :data-test="it.test" @click="pick(it.view)">
          <span class="pm-ico"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path v-for="d in it.paths" :key="d" :d="d" /></svg></span>
          <span class="pm-text"><b>{{ it.title }}</b><small>{{ it.desc }}</small></span>
          <svg class="pm-go" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6" /></svg>
        </button>
      </section>
      <section class="pm-group">
        <h4>{{ tr('projectMenu.analise') }}</h4>
        <button type="button" role="menuitem" class="pm-item" :class="{ 'is-expanded': followUpOpen }" :style="{ '--ic': '#b4324b' }" aria-haspopup="menu" :aria-expanded="followUpOpen" data-test="followup-project" @click="toggleFollowUp">
          <span class="pm-ico"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" /><path d="M14 2v6h6" /><path d="M8 13h8" /><path d="M8 17h5" /></svg></span>
          <span class="pm-text"><b>{{ tr('projectMenu.acompanhamento') }}</b><small>{{ tr('projectMenu.atualizacoesEAndamentoDoProjeto') }}</small></span>
          <svg class="pm-go pm-caret" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6" /></svg>
        </button>
        <div v-if="followUpOpen" class="pm-sub" role="menu" :aria-label="tr('projectMenu.acompanhamento')" data-test="followup-submenu">
          <button v-for="r in FOLLOW_UP" :key="r.view" type="button" role="menuitem" class="pm-item pm-subitem" :style="{ '--ic': '#b4324b' }" :data-test="r.test" @click="pick(r.view)">
            <span class="pm-text"><b>{{ r.title }}</b><small>{{ r.desc }}</small></span>
            <svg class="pm-go" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6" /></svg>
          </button>
        </div>
      </section>
      <section class="pm-group" data-test="settings-group">
        <h4>{{ SETTINGS_GROUP.title }}</h4>
        <button v-for="it in SETTINGS_GROUP.items" :key="it.view" type="button" role="menuitem" class="pm-item" :style="{ '--ic': it.color }" :data-test="it.test" @click="pick(it.view)">
          <span class="pm-ico"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path v-for="d in it.paths" :key="d" :d="d" /></svg></span>
          <span class="pm-text"><b>{{ it.title }}</b><small>{{ it.desc }}</small></span>
          <svg class="pm-go" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6" /></svg>
        </button>
      </section>
      </div>
    </div>
  </Teleport>
</template>

<style scoped>
.row-action-btn { display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; cursor: pointer; background-color: transparent; border: 1px solid transparent; border-radius: var(--radius-xs); transition: background-color var(--dur-1) var(--ease), border-color var(--dur-1) var(--ease), color var(--dur-1) var(--ease); }
.row-action-btn:focus-visible { outline: none; box-shadow: var(--ring); }
.row-action-btn--menu { color: var(--c-text-muted); border-color: var(--c-border-strong); }
.row-action-btn--menu:hover, .row-action-btn--menu.is-open { color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border-color: transparent; }

.pm-backdrop { position: fixed; inset: 0; z-index: 59; }
.pm { position: fixed; z-index: 60; display: flex; flex-direction: column; box-sizing: border-box; overflow: hidden; background: color-mix(in srgb, var(--c-surface) 94%, transparent); backdrop-filter: blur(14px); border: 1px solid var(--c-border); border-radius: 20px; box-shadow: 0 28px 56px -18px #15151570, 0 0 0 1px #6e3f7512; animation: pm-in 0.14s ease-out; transform-origin: top right; }
@keyframes pm-in { from { opacity: 0; transform: translateY(-6px) scale(0.97); } to { opacity: 1; transform: none; } }
@media (prefers-reduced-motion: reduce) { .pm { animation: none; } }

.pm-head { display: flex; align-items: center; gap: 0.75rem; padding: 0.95rem 1.1rem; color: #fff; background: linear-gradient(135deg, #43234a 0%, #6e3f75 60%, #a672b3 130%); }
.pm-avatar { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.4rem; height: 2.4rem; font-size: 0.82rem; font-weight: 800; background: #ffffff26; border: 1px solid #ffffff4d; border-radius: 12px; }
.pm-id { display: flex; flex-direction: column; min-width: 0; line-height: 1.25; }
.pm-id small { font-size: 0.66rem; font-weight: 700; letter-spacing: 0.08em; text-transform: uppercase; color: #ffffffbf; }
.pm-id b { overflow: hidden; font-size: var(--fs-base); text-overflow: ellipsis; white-space: nowrap; }

.pm-body { flex: 1; min-height: 0; overflow-y: auto; overscroll-behavior: contain; scrollbar-width: thin; }
.pm-head { flex: none; }
.pm-group { display: flex; flex-direction: column; gap: 2px; padding: 0.5rem 0.55rem 0.35rem; }
.pm-group + .pm-group { padding-top: 0.2rem; padding-bottom: 0.6rem; border-top: 1px solid var(--c-border); }
.pm-group h4 { margin: 0.2rem 0.55rem 0.3rem; font-size: 0.66rem; font-weight: 800; letter-spacing: 0.09em; text-transform: uppercase; color: var(--c-text-faint); }
.pm-item { display: flex; align-items: center; gap: 0.8rem; padding: 0.5rem 0.55rem; font: inherit; text-align: left; color: var(--c-text); cursor: pointer; background: transparent; border: 1px solid transparent; border-radius: 14px; transition: background-color 0.12s, border-color 0.12s, transform 0.12s; }
.pm-item:hover, .pm-item:focus-visible { outline: none; background: color-mix(in srgb, var(--ic) 9%, var(--c-surface)); border-color: color-mix(in srgb, var(--ic) 28%, transparent); }
.pm-item:focus-visible { box-shadow: var(--ring); }
.pm-ico { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.25rem; height: 2.25rem; color: #fff; background: linear-gradient(135deg, var(--ic), color-mix(in srgb, var(--ic) 70%, #fff)); border-radius: 11px; box-shadow: 0 8px 14px -8px var(--ic); transition: transform 0.12s; }
.pm-item:hover .pm-ico { transform: scale(1.06); }
.pm-text { display: flex; flex: 1; flex-direction: column; min-width: 0; line-height: 1.25; }
.pm-text b { font-size: var(--fs-sm); color: var(--c-ink); }
.pm-text small { font-size: 0.72rem; color: var(--c-text-muted); }
.pm-sub { display: flex; flex-direction: column; gap: 2px; margin: 2px 0 0 1.75rem; padding-left: 0.6rem; border-left: 2px solid color-mix(in srgb, var(--ic, #b4324b) 30%, transparent); }
.pm-subitem { padding: 0.4rem 0.55rem; }
.pm-caret { transition: transform 0.15s; }
.is-expanded .pm-caret { transform: rotate(180deg); }
.pm-item.is-expanded:hover .pm-caret { transform: rotate(180deg); }
.pm-go { flex: none; color: var(--c-text-faint); transition: transform 0.12s, color 0.12s; }
.pm-item:hover .pm-go, .pm-item:focus-visible .pm-go { color: var(--ic); transform: translateX(2px); }
</style>
