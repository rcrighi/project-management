<script setup lang="ts">
import { locale, useI18n } from '../i18n'
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { CATEGORIES, categoryInfo, initials, type NotificationGroup, type NotificationGroupInput } from '@/domain/projectNotifications/ProjectNotifications'
import { container } from '@/infrastructure/di/container'
import ConfirmDialog from '../components/ConfirmDialog.vue'
import NotificationGroupModal from '../components/NotificationGroupModal.vue'
import { useProjectNotifications } from '../composables/useProjectNotifications'
import AppShell from '../layouts/AppShell.vue'
const { tr, tl } = useI18n()

const route = useRoute()
const router = useRouter()
const projectId = String(route.params.id)
const n = useProjectNotifications(container, projectId)

const modal = ref(false)
const editing = ref<NotificationGroup | null>(null)
const deleting = ref<NotificationGroup | null>(null)
const modalError = ref('')

const go = (view: string) => router.push(`/projetos/${projectId}/${view}`)
const openNew = () => { editing.value = null; modalError.value = ''; n.error.value = ''; modal.value = true }
const openEdit = (g: NotificationGroup) => { editing.value = g; modalError.value = ''; n.error.value = ''; modal.value = true }

async function save(input: NotificationGroupInput) {
  modalError.value = ''
  if (await n.save(editing.value?.id ?? null, input)) modal.value = false
  else modalError.value = n.error.value
}
async function confirmDelete() {
  if (deleting.value) await n.remove(deleting.value)
  deleting.value = null
}

const stamp = (iso: string) => new Date(iso).toLocaleString(locale.value, { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })
const hasGroups = computed(() => n.groups.value.length > 0)
const shown = (g: NotificationGroup) => g.members.slice(0, 5)

onMounted(n.load)
</script>

<template>
  <AppShell active-nav="projetos">
    <section class="pn" data-test="project-notifications">
      <header class="pn-head">
        <button type="button" class="app-btn app-btn--outline pn-back" data-test="back" @click="router.push('/projetos')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M19 12H5" /><path d="M12 19l-7-7 7-7" /></svg>{{ tr('common.projetos') }}
        </button>
        <div class="pn-title">
          <h1>{{ tr('projectNotifications.notificacoesDoProjeto') }}</h1>
          <p>{{ tr('projectNotifications.definaQuemEAvisadoPor') }}</p>
        </div>
        <nav class="pn-nav" :aria-label="tr('common.visualizacao')">
          <button type="button" class="pn-nav-btn" data-test="to-schedule" @click="go('cronograma')">{{ tr('common.cronograma') }}</button>
          <button type="button" class="pn-nav-btn" data-test="to-dashboard" @click="go('dashboard')">{{ tr('common.dashboard') }}</button>
        </nav>
        <button type="button" class="app-btn app-btn--primary" data-test="add-group" @click="openNew">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14" /><path d="M5 12h14" /></svg>{{ tr('projectNotifications.novoGrupo') }}
        </button>
      </header>

      <p v-if="n.error.value && !modal" class="pn-msg" role="alert" data-test="error">{{ n.error.value }}</p>
      <p v-if="n.loading.value" class="pn-status" data-test="loading">{{ tr('projectNotifications.carregandoNotificacoes') }}</p>

      <template v-else>
        <div v-if="!n.emailEnabled.value" class="pn-warn" role="status" data-test="email-disabled">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3 2 21h20L12 3z" /><path d="M12 10v5" /><path d="M12 18h.01" /></svg>
          <span><b>{{ tr('projectNotifications.oEnvioDeEMail') }}</b> {{ tr('projectNotifications.osGruposFicamSalvosMas') }}</span>
          <RouterLink to="/configuracoes" class="pn-warn-link" data-test="go-settings">{{ tr('projectNotifications.configurarEMail') }}</RouterLink>
        </div>

        <section class="pn-cover" :aria-label="tr('projectNotifications.coberturaDasNotificacoes')" data-test="coverage">
          <div class="pn-cover-head">
            <b>{{ tr('projectNotifications.quemRecebeOQue') }}</b>
            <small data-test="recipient-count">{{ n.recipientCount.value }} {{ n.recipientCount.value === 1 ? tl('signatário ativo') : tl('signatários ativos') }}</small>
          </div>
          <ul class="pn-cover-list">
            <li v-for="c in CATEGORIES" :key="c.id" class="pn-cover-item" :class="{ 'is-empty': n.cover.value[c.id] === 0 }" :style="{ '--cc': c.color }" :title="n.cover.value[c.id] === 0 ? tl('Nenhum grupo ativo recebe este tipo') : `${n.cover.value[c.id]} grupo(s) recebem`" :data-test="`cover-${c.id}`">
              <span class="pn-cover-ico"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path v-for="d in c.icon" :key="d" :d="d" /></svg></span>
              <span class="pn-cover-label">{{ c.label }}</span>
              <b class="pn-cover-n">{{ n.cover.value[c.id] }}</b>
            </li>
          </ul>
          <p v-if="hasGroups && n.uncovered.value.length" class="pn-cover-note" data-test="uncovered">{{ tr('projectNotifications.ninguemRecebeN', { n: n.uncovered.value.map((c) => categoryInfo(c).label).join(', ') }) }}</p>
        </section>

        <ul v-if="hasGroups" class="pn-groups" data-test="group-list">
          <li v-for="g in n.groups.value" :key="g.id" class="pn-group" :class="{ 'is-off': !g.active }" data-test="group-card">
            <div class="pn-group-top">
              <div class="pn-group-id">
                <b class="pn-group-name" data-test="group-title">{{ g.name }}</b>
                <small v-if="g.description" class="pn-group-desc">{{ g.description }}</small>
              </div>
              <button type="button" class="pn-switch" :class="{ on: g.active }" role="switch" :aria-checked="g.active" :title="g.active ? tl('Ativo — clique para pausar') : tl('Pausado — clique para ativar')" :disabled="n.saving.value" data-test="toggle-group" @click="n.toggleActive(g)">
                <i /><span>{{ g.active ? tl('Ativo') : tl('Pausado') }}</span>
              </button>
            </div>

            <ul class="pn-cats" :aria-label="tr('projectNotifications.tiposRecebidos')">
              <li v-for="c in g.categories" :key="c" class="pn-cat" :style="{ '--cc': categoryInfo(c).color }" :title="categoryInfo(c).description" data-test="group-category">{{ categoryInfo(c).label }}</li>
            </ul>

            <div class="pn-members" data-test="group-members">
              <template v-if="g.members.length">
                <span v-for="m in shown(g)" :key="m.email" class="pn-avatar" :title="m.name ? `${m.name} <${m.email}>` : m.email">{{ initials(m.name || m.email) }}</span>
                <span v-if="g.members.length > 5" class="pn-avatar pn-avatar--more">+{{ g.members.length - 5 }}</span>
                <small class="pn-members-n">{{ g.members.length }} {{ g.members.length === 1 ? 'signatário' : 'signatários' }}</small>
              </template>
              <small v-else class="pn-members-none" data-test="no-members">{{ tr('projectNotifications.nenhumSignatarioAdicioneEMails') }}</small>
            </div>

            <p v-if="n.tests.value[g.id]" class="pn-test" :class="n.tests.value[g.id].pending ? '' : n.tests.value[g.id].sent ? 'is-ok' : 'is-fail'" :role="n.tests.value[g.id].sent ? 'status' : 'alert'" data-test="test-result">{{ n.tests.value[g.id].message }}</p>

            <div class="pn-actions">
              <button type="button" class="pn-btn" :disabled="!g.members.length || n.tests.value[g.id]?.pending" data-test="test-group" @click="n.test(g)">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M22 2 11 13" /><path d="M22 2 15 22l-4-9-9-4z" /></svg>{{ tr('projectNotifications.enviarTeste') }}
              </button>
              <button type="button" class="pn-btn" data-test="edit-group" @click="openEdit(g)">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z" /></svg>{{ tr('common.editar') }}
              </button>
              <button type="button" class="pn-btn pn-btn--danger" data-test="delete-group" @click="deleting = g">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg>{{ tr('common.excluir') }}
              </button>
            </div>
          </li>
        </ul>

        <div v-else class="pn-empty" data-test="empty">
          <span class="pn-empty-ico" aria-hidden="true">
            <svg width="30" height="30" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M18 8a6 6 0 0 0-12 0c0 7-3 9-3 9h18s-3-2-3-9" /><path d="M13.7 21a2 2 0 0 1-3.4 0" /></svg>
          </span>
          <b>{{ tr('projectNotifications.nenhumGrupoDeSignatarios') }}</b>
          <span>{{ tr('projectNotifications.crieGruposDiretoriaEquipeTecnica') }}</span>
          <button type="button" class="app-btn app-btn--primary" data-test="empty-add" @click="openNew">{{ tr('projectNotifications.criarOPrimeiroGrupo') }}</button>
        </div>

        <section class="pn-log" :aria-label="tr('projectNotifications.ultimosEnvios')" data-test="log">
          <h2>{{ tr('projectNotifications.ultimosEnvios') }}</h2>
          <ul v-if="n.log.value.length" class="pn-log-list">
            <li v-for="l in n.log.value" :key="l.id" class="pn-log-item" :class="{ 'is-fail': l.failed > 0 }" data-test="log-item">
              <span class="pn-log-dot" :style="{ '--cc': categoryInfo(l.category).color }" />
              <span class="pn-log-main"><b>{{ l.title }}</b><small>{{ categoryInfo(l.category).label }} · {{ l.groups }}<template v-if="l.isTest">{{ ' ' + tr('projectNotifications.teste') }}</template></small></span>
              <span class="pn-log-res" :title="l.error">{{ l.failed > 0 ? `${l.sent} enviado(s), ${l.failed} falha(s)` : `${l.sent} enviado(s)` }}</span>
              <time class="pn-log-at">{{ stamp(l.at) }}</time>
            </li>
          </ul>
          <p v-else class="pn-log-empty" data-test="log-empty">{{ tr('projectNotifications.nenhumEnvioAindaQuandoAlgo') }}</p>
        </section>
      </template>
    </section>

    <NotificationGroupModal :open="modal" :group="editing" :error="modalError" :saving="n.saving.value" @close="modal = false" @save="save" />
    <ConfirmDialog :open="deleting !== null" :message="tr('projectNotifications.excluirOGrupoQuotName', { name: deleting?.name })" detail="Os signatários deixam de receber as notificações deste grupo." :busy="n.saving.value" @cancel="deleting = null" @confirm="confirmDelete" />
  </AppShell>
</template>

<style scoped>
.pn { display: flex; flex-direction: column; gap: 1rem; max-width: 100%; }
.pn-head { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem 1rem; padding: 0.9rem 1.25rem; background: radial-gradient(120% 220% at 0% 0%, #6e3f7524 0%, transparent 55%), linear-gradient(135deg, var(--c-surface), var(--c-surface-2)); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.pn-back { border-radius: var(--radius-pill); }
.pn-title { flex: 1 1 14rem; min-width: 0; }
.pn-title h1 { margin: 0; font-size: 1.5rem; font-weight: 800; letter-spacing: -0.02em; line-height: 1.2; background: linear-gradient(90deg, var(--c-ink), var(--c-primary)); -webkit-background-clip: text; background-clip: text; -webkit-text-fill-color: transparent; }
.pn-title p { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.pn-nav { display: inline-flex; padding: 3px; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.pn-nav-btn { padding: 0.4rem 0.9rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 0; border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.pn-nav-btn:hover { color: var(--c-primary); background: var(--c-surface); }
.pn-msg { margin: 0; padding: 0.55rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-sm); }
.pn-status { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.pn-warn { display: flex; flex-wrap: wrap; align-items: center; gap: 0.6rem 0.8rem; padding: 0.75rem 1rem; font-size: var(--fs-sm); color: var(--t-warn-fg); background: linear-gradient(135deg, #fbf0e2, var(--c-surface)); border: 1px solid #f0d9b5; border-radius: 16px; }
.pn-warn > span { flex: 1 1 18rem; }
.pn-warn-link { padding: 0.35rem 0.9rem; font-size: var(--fs-xs); font-weight: 800; color: #fff; text-decoration: none; background: linear-gradient(135deg, #d6a45c, #b8860b); border-radius: var(--radius-pill); }

.pn-cover { padding: 1rem 1.15rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 18px; box-shadow: var(--shadow-xs); }
.pn-cover-head { display: flex; align-items: baseline; justify-content: space-between; gap: 1rem; margin-bottom: 0.7rem; }
.pn-cover-head b { font-size: 0.95rem; color: var(--c-ink); }
.pn-cover-head small { font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); }
.pn-cover-list { display: flex; flex-wrap: wrap; gap: 0.5rem; margin: 0; padding: 0; list-style: none; }
.pn-cover-item { --cc: #6e3f75; display: inline-flex; align-items: center; gap: 0.45rem; padding: 0.3rem 0.7rem 0.3rem 0.35rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-ink); background: color-mix(in srgb, var(--cc) 8%, var(--c-surface)); border: 1px solid color-mix(in srgb, var(--cc) 30%, transparent); border-radius: var(--radius-pill); }
.pn-cover-ico { display: inline-flex; align-items: center; justify-content: center; width: 1.45rem; height: 1.45rem; color: #fff; background: var(--cc); border-radius: 50%; }
.pn-cover-n { min-width: 1.2rem; padding: 0 0.3rem; text-align: center; color: var(--cc); }
.pn-cover-item.is-empty { color: var(--c-text-faint); background: var(--c-surface-2); border: 1px dashed var(--c-border-strong); }
.pn-cover-item.is-empty .pn-cover-ico { background: var(--c-border-strong); }
.pn-cover-item.is-empty .pn-cover-n { color: var(--c-text-faint); }
.pn-cover-note { margin: 0.7rem 0 0; font-size: var(--fs-xs); font-weight: 600; color: var(--t-warn-fg); }

.pn-groups { display: grid; grid-template-columns: repeat(auto-fill, minmax(21rem, 1fr)); gap: 0.9rem; margin: 0; padding: 0; list-style: none; }
.pn-group { display: flex; flex-direction: column; gap: 0.8rem; padding: 1.05rem 1.15rem; background: var(--c-surface); border: 1px solid var(--c-border); border-top: 3px solid var(--c-primary); border-radius: 18px; box-shadow: var(--shadow-xs); transition: transform var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease); }
.pn-group:hover { transform: translateY(-1px); box-shadow: var(--shadow-md); }
.pn-group.is-off { border-top-color: var(--c-border-strong); }
.pn-group.is-off .pn-cats, .pn-group.is-off .pn-members { opacity: 0.55; }
.pn-group-top { display: flex; align-items: flex-start; justify-content: space-between; gap: 0.75rem; }
.pn-group-id { display: flex; flex-direction: column; min-width: 0; line-height: 1.3; }
.pn-group-name { overflow: hidden; font-size: 1.05rem; text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.pn-group-desc { font-size: var(--fs-xs); color: var(--c-text-muted); }
.pn-switch { display: inline-flex; flex: none; align-items: center; gap: 0.45rem; padding: 0.22rem 0.7rem 0.22rem 0.3rem; font: inherit; font-size: var(--fs-xs); font-weight: 800; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface-3); border: 1px solid transparent; border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.pn-switch i { width: 1.05rem; height: 1.05rem; background: var(--c-border-strong); border-radius: 50%; transition: all var(--dur-1) var(--ease); }
.pn-switch.on { color: var(--c-success); background: var(--c-success-bg); }
.pn-switch.on i { background: var(--c-success); box-shadow: 0 0 0 3px #1f8f5f33; }
.pn-switch:focus-visible { outline: none; box-shadow: var(--ring); }
.pn-cats { display: flex; flex-wrap: wrap; gap: 0.35rem; margin: 0; padding: 0; list-style: none; }
.pn-cat { --cc: #6e3f75; padding: 0.15rem 0.6rem; font-size: 0.7rem; font-weight: 800; color: var(--cc); background: color-mix(in srgb, var(--cc) 11%, transparent); border-radius: var(--radius-pill); }
.pn-members { display: flex; flex-wrap: wrap; align-items: center; gap: 0.3rem; }
.pn-avatar { display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; margin-left: -0.35rem; font-size: 0.66rem; font-weight: 800; color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border: 2px solid var(--c-surface); border-radius: 50%; }
.pn-avatar:first-child { margin-left: 0; }
.pn-avatar--more { color: var(--c-text-muted); background: var(--c-surface-3); }
.pn-members-n { margin-left: 0.4rem; font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-muted); }
.pn-members-none { font-size: var(--fs-xs); color: var(--t-warn-fg); }
.pn-test { margin: 0; padding: 0.4rem 0.7rem; font-size: var(--fs-xs); font-weight: 600; line-height: 1.4; color: var(--c-text-muted); background: var(--c-surface-2); border-radius: 10px; }
.pn-test.is-ok { color: var(--c-success); background: var(--c-success-bg); }
.pn-test.is-fail { color: var(--c-danger); background: var(--c-danger-bg); }
.pn-actions { display: flex; flex-wrap: wrap; gap: 0.45rem; margin-top: auto; padding-top: 0.6rem; border-top: 1px solid var(--c-border); }
.pn-btn { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.32rem 0.75rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); cursor: pointer; background: transparent; border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.pn-btn:hover:not(:disabled) { background: var(--c-primary-50); border-color: var(--c-primary-600); }
.pn-btn:disabled { cursor: not-allowed; opacity: 0.45; }
.pn-btn:focus-visible { outline: none; box-shadow: var(--ring); }
.pn-btn--danger { margin-left: auto; color: var(--c-danger-solid); border-color: var(--c-danger-border); }
.pn-btn--danger:hover:not(:disabled) { color: var(--c-danger); background: var(--c-danger-bg); border-color: var(--c-danger); }

.pn-empty { display: flex; flex-direction: column; align-items: center; gap: 0.4rem; padding: 3rem 1rem; text-align: center; font-size: var(--fs-sm); color: var(--c-text-muted); background: radial-gradient(60% 120% at 50% 0%, #6e3f7512, transparent 70%), var(--c-surface); border: 1px dashed var(--c-border-strong); border-radius: 18px; }
.pn-empty b { font-size: 1.05rem; color: var(--c-ink); }
.pn-empty > span:not(.pn-empty-ico) { max-width: 34rem; }
.pn-empty-ico { display: inline-flex; align-items: center; justify-content: center; width: 4rem; height: 4rem; margin-bottom: 0.3rem; color: var(--c-primary); background: var(--c-primary-50); border-radius: 50%; box-shadow: 0 0 0 8px #6e3f7510; }

.pn-log { padding: 1rem 1.15rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 18px; box-shadow: var(--shadow-xs); }
.pn-log h2 { margin: 0 0 0.6rem; font-size: 0.95rem; color: var(--c-ink); }
.pn-log-list { display: flex; flex-direction: column; margin: 0; padding: 0; list-style: none; }
.pn-log-item { display: grid; grid-template-columns: auto minmax(0, 1fr) auto auto; align-items: center; gap: 0.7rem; padding: 0.55rem 0.2rem; border-bottom: 1px solid var(--c-border); font-size: var(--fs-sm); }
.pn-log-item:last-child { border-bottom: none; }
.pn-log-dot { --cc: #6e3f75; width: 0.6rem; height: 0.6rem; background: var(--cc); border-radius: 50%; }
.pn-log-main { display: flex; flex-direction: column; min-width: 0; line-height: 1.3; }
.pn-log-main b { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.pn-log-main small { overflow: hidden; font-size: var(--fs-xs); text-overflow: ellipsis; white-space: nowrap; color: var(--c-text-muted); }
.pn-log-res { font-size: var(--fs-xs); font-weight: 700; color: var(--c-success); }
.pn-log-item.is-fail .pn-log-res { color: var(--c-danger); }
.pn-log-at { font-size: var(--fs-xs); color: var(--c-text-faint); font-variant-numeric: tabular-nums; }
.pn-log-empty { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
@media (max-width: 720px) { .pn-log-item { grid-template-columns: auto minmax(0, 1fr); } .pn-log-res, .pn-log-at { grid-column: 2; } }
</style>
