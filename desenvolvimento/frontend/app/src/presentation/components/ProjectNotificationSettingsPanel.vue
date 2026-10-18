<script setup lang="ts">
import { computed, onMounted, watch } from 'vue'
import { useRouter } from 'vue-router'
import {
  daysLabel, DUE_SOON_LIMITS, notificationState, STALE_LIMITS, STATE_LABELS, TASK_UPDATE_LIMITS, workdaysLabel,
} from '@/domain/projectNotifications/ProjectNotificationSettings'
import { formatBR } from '@/domain/schedules/dates'
import { ALL_CATEGORIES, CATEGORIES } from '@/domain/projectNotifications/ProjectNotifications'
import { container } from '@/infrastructure/di/container'
import { useProjectNotificationSettings } from '../composables/useProjectNotificationSettings'
import ToggleSwitch from './ToggleSwitch.vue'

const props = defineProps<{ projectId: string }>()
const emit = defineEmits<{ loaded: [projectName: string] }>()
const router = useRouter()
const s = useProjectNotificationSettings(container, props.projectId)

onMounted(s.load)
watch(() => s.saved.value?.projectName, (name) => { if (name) emit('loaded', name) })

const state = computed(() => notificationState(s.draft.value))
const activeCount = computed(() => s.draft.value.categories.length)
const saved = computed(() => s.saved.value)
const defaults = computed(() => ({ soon: saved.value?.defaultDueSoonDays ?? 3, stale: saved.value?.defaultStaleDays ?? 7, track: saved.value?.defaultTaskUpdateDays ?? 1 }))
const soonDays = computed(() => s.draft.value.dueSoonDays ?? defaults.value.soon)
const staleDays = computed(() => s.draft.value.staleDays ?? defaults.value.stale)

function setSoon(v: number | null) { s.draft.value = { ...s.draft.value, dueSoonDays: v === null ? null : clamp(v, DUE_SOON_LIMITS) }; s.notice.value = '' }
function setStale(v: number | null) { s.draft.value = { ...s.draft.value, staleDays: v === null ? null : clamp(v, STALE_LIMITS) }; s.notice.value = '' }
function clamp(v: number, l: { min: number; max: number }) { return Number.isFinite(v) ? Math.min(l.max, Math.max(l.min, Math.round(v))) : l.min }
const trackDays = computed(() => s.draft.value.taskUpdateDays ?? defaults.value.track)
function setTrack(v: number | null) { s.draft.value = { ...s.draft.value, taskUpdateDays: v === null ? null : clamp(v, TASK_UPDATE_LIMITS) }; s.notice.value = ''; s.sendResult.value = null }
const shortDate = (iso: string) => formatBR(iso).slice(0, 5)
const sendBlockedReason = computed(() => s.dirty.value ? 'Salve a configuração para enviar o lembrete.' : !s.preview.value?.items.length ? 'Nenhuma atividade está sem atualização agora.' : '')
function setEmail(on: boolean) { s.draft.value = { ...s.draft.value, emailEnabled: on }; s.notice.value = '' }
const onNumber = (e: Event, set: (v: number) => void) => set(Number((e.target as HTMLInputElement).value))
</script>

<template>
  <div class="ps" data-test="project-notification-settings">
    <p v-if="s.error.value" class="ps-erro" role="alert" data-test="ps-error">{{ s.error.value }}</p>
    <div v-if="s.loading.value && !saved" class="ps-skeleton" data-test="ps-loading" aria-busy="true"><i /><i /><i /></div>

    <template v-else-if="saved">
      <!-- Resumo -->
      <section class="ps-hero" :class="`is-${state}`" data-test="ps-summary">
        <span class="ps-hero-ico" aria-hidden="true">
          <svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 8a6 6 0 0 0-12 0c0 7-3 9-3 9h18s-3-2-3-9" /><path d="M13.7 21a2 2 0 0 1-3.4 0" /></svg>
        </span>
        <div class="ps-hero-main">
          <span class="ps-state" data-test="ps-state"><i />{{ STATE_LABELS[state] }}</span>
          <h4>{{ !s.draft.value.emailEnabled ? 'Os e-mails deste projeto estão pausados' : `${activeCount} de ${ALL_CATEGORIES.length} tipos de alteração geram aviso` }}</h4>
          <p>Alertas de prazo: tarefas a vencer em {{ daysLabel(soonDays) }} · projeto parado após {{ daysLabel(staleDays) }} sem atualização<template v-if="s.draft.value.taskUpdateDays !== null"> · atividades sem acompanhamento após {{ workdaysLabel(trackDays) }}</template>.</p>
        </div>
        <button type="button" class="ps-link-btn" data-test="ps-groups" @click="router.push(`/projetos/${projectId}/notificacoes`)">
          Grupos de signatários
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6" /></svg>
        </button>
      </section>

      <p v-if="s.systemEmailEnabled.value === false" class="ps-warn" role="status" data-test="ps-system-off">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3 2 21h20L12 3z" /><path d="M12 10v5" /><path d="M12 18h.01" /></svg>
        <span>O envio de e-mail do sistema está desativado, então nenhum aviso sai, seja qual for esta configuração.
          <button type="button" class="ps-inline-link" @click="router.push('/configuracoes')">Configurar o e-mail do sistema</button></span>
      </p>

      <!-- 1. Envio -->
      <section class="ps-card" data-test="ps-card-email">
        <header class="ps-card-head">
          <span class="ps-num">1</span>
          <div><h5>Envio de e-mails do projeto</h5><p>Liga ou pausa os avisos por e-mail dos grupos de signatários deste projeto.</p></div>
        </header>
        <div class="ps-switch" :class="{ on: s.draft.value.emailEnabled }">
          <ToggleSwitch :model-value="s.draft.value.emailEnabled" :label="s.draft.value.emailEnabled ? 'Notificações por e-mail ativas' : 'Notificações por e-mail pausadas'" data-test="ps-email" @update:model-value="setEmail" />
          <small>{{ s.draft.value.emailEnabled ? 'Os grupos recebem os tipos de alteração escolhidos abaixo.' : 'Nenhum grupo recebe e-mail deste projeto até você reativar.' }}</small>
        </div>
        <p class="ps-fine"><b>Menções</b> em comentários e o <b>e-mail de teste</b> dos grupos continuam sendo enviados mesmo com o projeto pausado.</p>
      </section>

      <!-- 2. Tipos -->
      <section class="ps-card" :class="{ 'is-muted': !s.draft.value.emailEnabled }" data-test="ps-card-categories">
        <header class="ps-card-head">
          <span class="ps-num">2</span>
          <div><h5>Tipos de alteração que geram aviso</h5><p>Desmarque o que não precisa ser comunicado. Vale para todos os grupos do projeto, além do que cada grupo assinou.</p></div>
          <span class="ps-count" data-test="ps-count">{{ activeCount }}/{{ ALL_CATEGORIES.length }}</span>
        </header>
        <div class="ps-bulk">
          <button type="button" class="ps-chip-btn" data-test="ps-all" :disabled="activeCount === ALL_CATEGORIES.length" @click="s.setAllCategories(true)">Selecionar todos</button>
          <button type="button" class="ps-chip-btn" data-test="ps-none" :disabled="activeCount === 0" @click="s.setAllCategories(false)">Limpar</button>
        </div>
        <ul class="ps-tiles">
          <li v-for="c in CATEGORIES" :key="c.id">
            <button type="button" class="ps-tile" :class="{ on: s.draft.value.categories.includes(c.id) }" :style="{ '--tc': c.color }" :aria-pressed="s.draft.value.categories.includes(c.id)" :data-test="`ps-cat-${c.id}`" @click="s.toggleCategory(c.id)">
              <span class="ps-tile-ico"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path v-for="d in c.icon" :key="d" :d="d" /></svg></span>
              <span class="ps-tile-text"><b>{{ c.label }}</b><small>{{ c.description }}</small><em>{{ c.example }}</em></span>
              <span class="ps-check" aria-hidden="true"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.4" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12l5 5L20 7" /></svg></span>
            </button>
          </li>
        </ul>
      </section>

      <!-- 3. Alertas de prazo -->
      <section class="ps-card" data-test="ps-card-alerts">
        <header class="ps-card-head">
          <span class="ps-num">3</span>
          <div><h5>Alertas de prazo</h5><p>Quando o sino de alertas e a página de atualizações avisam sobre este projeto.</p></div>
        </header>
        <div class="ps-limits">
          <article class="ps-limit" data-test="ps-limit-soon">
            <h6>Tarefas a vencer</h6>
            <p>Avisar quando faltarem até <b>{{ daysLabel(soonDays) }}</b> para o prazo de uma tarefa.</p>
            <div class="ps-mode" role="radiogroup" aria-label="Antecedência dos alertas">
              <button type="button" role="radio" :aria-checked="s.draft.value.dueSoonDays === null" :class="{ on: s.draft.value.dueSoonDays === null }" data-test="ps-soon-default" @click="setSoon(null)">Padrão ({{ defaults.soon }})</button>
              <button type="button" role="radio" :aria-checked="s.draft.value.dueSoonDays !== null" :class="{ on: s.draft.value.dueSoonDays !== null }" data-test="ps-soon-custom" @click="setSoon(s.draft.value.dueSoonDays ?? defaults.soon)">Personalizado</button>
            </div>
            <div v-if="s.draft.value.dueSoonDays !== null" class="ps-stepper" data-test="ps-soon-stepper">
              <button type="button" aria-label="Diminuir" data-test="ps-soon-dec" :disabled="soonDays <= DUE_SOON_LIMITS.min" @click="setSoon(soonDays - 1)">−</button>
              <input type="number" :min="DUE_SOON_LIMITS.min" :max="DUE_SOON_LIMITS.max" :value="soonDays" aria-label="Dias de antecedência" data-test="ps-soon-input" @change="onNumber($event, setSoon)" />
              <button type="button" aria-label="Aumentar" data-test="ps-soon-inc" :disabled="soonDays >= DUE_SOON_LIMITS.max" @click="setSoon(soonDays + 1)">+</button>
              <span>dias · de {{ DUE_SOON_LIMITS.min }} a {{ DUE_SOON_LIMITS.max }}</span>
            </div>
          </article>

          <article class="ps-limit" data-test="ps-limit-stale">
            <h6>Projeto parado</h6>
            <p>Avisar quando o projeto ficar <b>{{ daysLabel(staleDays) }}</b> sem nenhuma atualização.</p>
            <div class="ps-mode" role="radiogroup" aria-label="Dias sem atualização">
              <button type="button" role="radio" :aria-checked="s.draft.value.staleDays === null" :class="{ on: s.draft.value.staleDays === null }" data-test="ps-stale-default" @click="setStale(null)">Padrão ({{ defaults.stale }})</button>
              <button type="button" role="radio" :aria-checked="s.draft.value.staleDays !== null" :class="{ on: s.draft.value.staleDays !== null }" data-test="ps-stale-custom" @click="setStale(s.draft.value.staleDays ?? defaults.stale)">Personalizado</button>
            </div>
            <div v-if="s.draft.value.staleDays !== null" class="ps-stepper" data-test="ps-stale-stepper">
              <button type="button" aria-label="Diminuir" data-test="ps-stale-dec" :disabled="staleDays <= STALE_LIMITS.min" @click="setStale(staleDays - 1)">−</button>
              <input type="number" :min="STALE_LIMITS.min" :max="STALE_LIMITS.max" :value="staleDays" aria-label="Dias sem atualização" data-test="ps-stale-input" @change="onNumber($event, setStale)" />
              <button type="button" aria-label="Aumentar" data-test="ps-stale-inc" :disabled="staleDays >= STALE_LIMITS.max" @click="setStale(staleDays + 1)">+</button>
              <span>dias · de {{ STALE_LIMITS.min }} a {{ STALE_LIMITS.max }}</span>
            </div>
          </article>

          <article class="ps-limit ps-limit--wide" :class="{ on: s.draft.value.taskUpdateDays !== null }" data-test="ps-limit-track">
            <header class="ps-track-head">
              <div>
                <h6>Tarefa sem atualização</h6>
                <p v-if="s.draft.value.taskUpdateDays !== null">Avisar quando uma atividade em execução ficar <b>{{ workdaysLabel(trackDays) }}</b> sem atualização de acompanhamento, contando a partir da data prevista de execução.</p>
                <p v-else>Acompanhe se as atividades estão sendo atualizadas: avise quando uma atividade que já deveria estar em execução ficar sem registro de andamento.</p>
              </div>
              <ToggleSwitch :model-value="s.draft.value.taskUpdateDays !== null" :label="s.draft.value.taskUpdateDays !== null ? 'Ligado' : 'Desligado'" data-test="ps-track-toggle" @update:model-value="setTrack($event ? defaults.track : null)" />
            </header>

            <template v-if="s.draft.value.taskUpdateDays !== null">
              <div class="ps-stepper" data-test="ps-track-stepper">
                <button type="button" aria-label="Diminuir" data-test="ps-track-dec" :disabled="trackDays <= TASK_UPDATE_LIMITS.min" @click="setTrack(trackDays - 1)">−</button>
                <input type="number" :min="TASK_UPDATE_LIMITS.min" :max="TASK_UPDATE_LIMITS.max" :value="trackDays" aria-label="Dias úteis sem atualização da atividade" data-test="ps-track-input" @change="onNumber($event, setTrack)" />
                <button type="button" aria-label="Aumentar" data-test="ps-track-inc" :disabled="trackDays >= TASK_UPDATE_LIMITS.max" @click="setTrack(trackDays + 1)">+</button>
                <span>dias úteis · de {{ TASK_UPDATE_LIMITS.min }} a {{ TASK_UPDATE_LIMITS.max }} · sábados e domingos não contam</span>
              </div>

              <div class="ps-rule" data-test="ps-track-rule">
                <p><b>Como funciona.</b> Uma atividade prevista para começar ontem precisa, hoje, de uma atualização. Se não houve evolução, ela precisa de pelo menos uma anotação com o motivo ou de um impedimento cadastrado.</p>
                <ul class="ps-counts" aria-label="O que conta como atualização">
                  <li><i style="--cc: #2e9e6b" />Evolução do andamento (% concluído ou estado)</li>
                  <li><i style="--cc: #3f5fae" />Anotação (diário da tarefa ou campo de anotações)</li>
                  <li><i style="--cc: #e05a2b" />Impedimento registrado ou alterado (impacto)</li>
                </ul>
              </div>

              <div class="ps-preview" data-test="ps-track-preview">
                <header>
                  <h6>Atividades sem atualização agora</h6>
                  <span v-if="s.preview.value" class="ps-count-pill" :class="{ ok: !s.preview.value.items.length }" data-test="ps-preview-count">{{ s.preview.value.items.length }} de {{ s.preview.value.inExecution }} em execução</span>
                </header>
                <p v-if="s.previewError.value" class="ps-erro" role="alert" data-test="ps-preview-error">{{ s.previewError.value }}</p>
                <div v-else-if="!s.preview.value" class="ps-mini-skeleton" aria-busy="true" data-test="ps-preview-loading"><i /><i /></div>
                <p v-else-if="s.preview.value && !s.preview.value.items.length" class="ps-all-ok" data-test="ps-preview-empty">
                  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 12l5 5L20 7" /></svg>
                  {{ s.preview.value.inExecution ? 'Todas as atividades em execução estão acompanhadas.' : 'Nenhuma atividade em execução no momento.' }}
                </p>
                <ul v-else-if="s.preview.value" class="ps-pending" :class="{ loading: s.previewLoading.value }" data-test="ps-preview-list">
                  <li v-for="i in s.preview.value.items.slice(0, 8)" :key="i.taskId" data-test="ps-preview-item">
                    <span class="ps-idle"><b>{{ i.idleWorkdays }}</b><small>{{ i.idleWorkdays === 1 ? 'dia útil' : 'dias úteis' }}</small></span>
                    <span class="ps-pending-main">
                      <b>#{{ i.rowNumber }} {{ i.name }}</b>
                      <small>
                        <template v-if="i.resources">{{ i.resources }} · </template>previsto desde {{ shortDate(i.start) }} ·
                        {{ i.lastUpdate ? `última atualização em ${shortDate(i.lastUpdate)}` : 'nunca atualizada' }} · {{ i.percentComplete }}%
                      </small>
                    </span>
                  </li>
                  <li v-if="s.preview.value.items.length > 8" class="ps-more">… e mais {{ s.preview.value.items.length - 8 }} atividade(s)</li>
                </ul>
              </div>

              <div class="ps-send">
                <p>O lembrete é enviado <b>uma vez por dia útil, pela manhã</b>, aos grupos que recebem o tipo <b>Tarefas</b>, e as atividades também aparecem no sino de alertas.</p>
                <div class="ps-send-actions">
                  <button type="button" class="app-btn app-btn--outline" data-test="ps-send" :disabled="s.sending.value || !!sendBlockedReason" :title="sendBlockedReason" @click="s.sendReminder">{{ s.sending.value ? 'Enviando...' : 'Enviar lembrete agora' }}</button>
                  <small v-if="sendBlockedReason" class="ps-fine" data-test="ps-send-blocked">{{ sendBlockedReason }}</small>
                </div>
                <p v-if="s.sendError.value" class="ps-erro" role="alert" data-test="ps-send-error">{{ s.sendError.value }}</p>
                <p v-else-if="s.sendResult.value" class="ps-send-result" :class="{ bad: s.sendResult.value.skipped || s.sendResult.value.failed > 0 }" role="status" data-test="ps-send-result">
                  <template v-if="s.sendResult.value.skipped">Não enviado: {{ s.sendResult.value.skipReason }}</template>
                  <template v-else>✓ Lembrete enviado para {{ s.sendResult.value.delivered }} de {{ s.sendResult.value.recipients }} destinatário(s) com {{ s.sendResult.value.tasks }} atividade(s).<template v-if="s.sendResult.value.failed"> {{ s.sendResult.value.failed }} falharam.</template></template>
                </p>
              </div>
            </template>
          </article>
        </div>
      </section>

      <!-- Barra de salvar -->
      <div class="ps-bar" :class="{ dirty: s.dirty.value }" data-test="ps-bar" role="status">
        <span v-if="s.dirty.value" class="ps-bar-msg"><i />Alterações não salvas</span>
        <span v-else-if="s.notice.value" class="ps-bar-msg ok" data-test="ps-notice">✓ {{ s.notice.value }}</span>
        <span v-else class="ps-bar-msg muted">{{ saved.isDefault ? 'Usando a configuração padrão.' : 'Tudo salvo.' }}</span>
        <span class="ps-bar-actions">
          <button type="button" class="app-btn app-btn--outline" data-test="ps-discard" :disabled="!s.dirty.value || s.saving.value" @click="s.discard">Descartar</button>
          <button type="button" class="app-btn app-btn--primary" data-test="ps-save" :disabled="!s.dirty.value || s.saving.value" @click="s.save">{{ s.saving.value ? 'Salvando...' : 'Salvar configuração' }}</button>
        </span>
      </div>
    </template>
  </div>
</template>

<style scoped>
.ps { display: flex; flex-direction: column; gap: 1rem; }
.ps-erro { margin: 0; padding: 0.7rem 1rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.ps-skeleton { display: grid; gap: 0.8rem; }
.ps-skeleton i { display: block; height: 6rem; border-radius: 18px; background: linear-gradient(90deg, var(--c-surface-3), var(--c-surface-2), var(--c-surface-3)); background-size: 200% 100%; animation: ps-shimmer 1.2s linear infinite; }
@keyframes ps-shimmer { to { background-position: -200% 0; } }

.ps-hero { --hc: #2e9e6b; position: relative; display: flex; flex-wrap: wrap; align-items: center; gap: 1rem 1.2rem; padding: 1.2rem 1.4rem; overflow: hidden; color: #fff; background: radial-gradient(120% 160% at 0% 0%, color-mix(in srgb, var(--hc) 55%, #6e3f75) 0%, transparent 60%), linear-gradient(135deg, #43234a, #1f1524); border-radius: 20px; box-shadow: 0 18px 36px -24px #43234a; }
.ps-hero.is-partial { --hc: #e8a013; }
.ps-hero.is-off { --hc: #c9302c; }
.ps-hero-ico { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 3.2rem; height: 3.2rem; color: #f3dfb8; background: #ffffff1c; border: 1px solid #ffffff3d; border-radius: 16px; box-shadow: 0 0 28px color-mix(in srgb, var(--hc) 50%, transparent); }
.ps-hero-main { flex: 1 1 18rem; min-width: 0; }
.ps-hero-main h4 { margin: 0.35rem 0 0.15rem; font-size: 1.1rem; font-weight: 800; letter-spacing: -0.01em; }
.ps-hero-main p { margin: 0; font-size: var(--fs-sm); opacity: 0.82; }
.ps-state { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.15rem 0.7rem; font-size: 0.68rem; font-weight: 800; letter-spacing: 0.07em; text-transform: uppercase; color: #fff; background: color-mix(in srgb, var(--hc) 38%, transparent); border: 1px solid color-mix(in srgb, var(--hc) 70%, transparent); border-radius: var(--radius-pill); }
.ps-state i { width: 0.5rem; height: 0.5rem; background: var(--hc); border-radius: 50%; box-shadow: 0 0 0 3px color-mix(in srgb, var(--hc) 35%, transparent); }
.ps-link-btn { display: inline-flex; align-items: center; gap: 0.3rem; padding: 0.45rem 1rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: #fff; cursor: pointer; background: #ffffff1f; border: 1px solid #ffffff40; border-radius: var(--radius-pill); transition: background var(--dur-1) var(--ease); }
.ps-link-btn:hover { background: #ffffff38; }

.ps-warn { display: flex; align-items: flex-start; gap: 0.6rem; margin: 0; padding: 0.7rem 1rem; font-size: var(--fs-sm); color: #7a5200; background: #fdf3d6; border: 1px solid #f0d9b3; border-radius: var(--radius-md); }
.ps-warn svg { flex: none; margin-top: 0.15rem; }
.ps-inline-link { padding: 0; font: inherit; font-weight: 700; color: var(--c-primary); text-decoration: underline; cursor: pointer; background: none; border: 0; }

.ps-card { display: flex; flex-direction: column; gap: 0.9rem; padding: 1.2rem 1.3rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 20px; box-shadow: 0 1px 2px #1515150a, 0 14px 30px -24px #15151540; transition: opacity var(--dur-2) var(--ease); }
.ps-card.is-muted .ps-tiles, .ps-card.is-muted .ps-bulk { opacity: 0.5; }
.ps-card-head { display: flex; align-items: flex-start; gap: 0.8rem; }
.ps-card-head > div { flex: 1; min-width: 0; }
.ps-card-head h5 { margin: 0; font-size: 1rem; font-weight: 800; color: var(--c-ink); }
.ps-card-head p { margin: 0.1rem 0 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.ps-num { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; font-size: 0.85rem; font-weight: 800; color: #fff; background: linear-gradient(135deg, #8a52a3, #5a2f66); border-radius: 50%; box-shadow: 0 6px 12px -6px #6e3f75; }
.ps-count { padding: 0.15rem 0.7rem; font-size: var(--fs-sm); font-weight: 800; font-variant-numeric: tabular-nums; color: var(--c-primary); background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); }

.ps-switch { display: flex; flex-direction: column; gap: 0.35rem; padding: 0.9rem 1.1rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-left: 4px solid #c9302c; border-radius: 14px; transition: all var(--dur-2) var(--ease); }
.ps-switch.on { background: color-mix(in srgb, #2e9e6b 8%, var(--c-surface)); border-left-color: #2e9e6b; }
.ps-switch small { font-size: var(--fs-xs); color: var(--c-text-muted); }
.ps-fine { margin: 0; font-size: var(--fs-xs); color: var(--c-text-faint); }

.ps-bulk { display: flex; gap: 0.4rem; }
.ps-chip-btn { padding: 0.25rem 0.85rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); cursor: pointer; background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); }
.ps-chip-btn:hover:not(:disabled) { color: #fff; background: var(--c-primary); }
.ps-chip-btn:disabled { opacity: 0.45; cursor: default; }
.ps-tiles { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(100%, 19rem), 1fr)); gap: 0.7rem; margin: 0; padding: 0; list-style: none; transition: opacity var(--dur-2) var(--ease); }
.ps-tile { --tc: #6e3f75; position: relative; display: flex; align-items: flex-start; gap: 0.75rem; width: 100%; height: 100%; padding: 0.85rem 2.4rem 0.85rem 0.9rem; font: inherit; text-align: left; color: var(--c-text); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: 16px; transition: all var(--dur-2) var(--ease); }
.ps-tile:hover { border-color: var(--tc); transform: translateY(-1px); }
.ps-tile:focus-visible { outline: none; box-shadow: var(--ring); }
.ps-tile.on { background: linear-gradient(165deg, color-mix(in srgb, var(--tc) 11%, var(--c-surface)), var(--c-surface) 75%); border-color: var(--tc); box-shadow: 0 0 0 2px color-mix(in srgb, var(--tc) 28%, transparent); }
.ps-tile-ico { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.2rem; height: 2.2rem; color: var(--tc); background: color-mix(in srgb, var(--tc) 12%, var(--c-surface)); border-radius: 11px; transition: all var(--dur-2) var(--ease); }
.ps-tile.on .ps-tile-ico { color: #fff; background: var(--tc); box-shadow: 0 8px 14px -8px var(--tc); }
.ps-tile-text { display: flex; flex-direction: column; gap: 0.15rem; min-width: 0; }
.ps-tile-text b { color: var(--c-ink); }
.ps-tile-text small { font-size: var(--fs-xs); line-height: 1.4; color: var(--c-text-muted); }
.ps-tile-text em { font-size: 0.7rem; font-style: italic; color: var(--c-text-faint); }
.ps-check { position: absolute; top: 0.7rem; right: 0.7rem; display: inline-flex; align-items: center; justify-content: center; width: 1.3rem; height: 1.3rem; color: transparent; border: 2px solid var(--c-border-strong); border-radius: 50%; transition: all var(--dur-2) var(--ease); }
.ps-tile.on .ps-check { color: #fff; background: var(--tc); border-color: var(--tc); }

.ps-limits { display: grid; grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr)); gap: 0.8rem; }
.ps-limit { display: flex; flex-direction: column; gap: 0.6rem; padding: 1rem 1.1rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: 16px; }
.ps-limit h6 { margin: 0; font-size: 0.72rem; font-weight: 800; letter-spacing: 0.07em; text-transform: uppercase; color: var(--c-primary); }
.ps-limit p { margin: 0; font-size: var(--fs-sm); color: var(--c-text); }
.ps-mode { display: inline-flex; align-self: flex-start; padding: 0.2rem; gap: 0.15rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-pill); }
.ps-mode button { padding: 0.3rem 0.85rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 0; border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.ps-mode button.on { color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); box-shadow: 0 6px 12px -8px #6e3f75; }
.ps-limit--wide { grid-column: 1 / -1; gap: 0.9rem; }
.ps-limit--wide.on { background: linear-gradient(165deg, color-mix(in srgb, #3f5fae 7%, var(--c-surface)), var(--c-surface-2)); border-color: color-mix(in srgb, #3f5fae 30%, var(--c-border)); }
.ps-track-head { display: flex; flex-wrap: wrap; align-items: flex-start; justify-content: space-between; gap: 0.8rem; }
.ps-track-head > div { flex: 1 1 22rem; min-width: 0; }
.ps-track-head p { margin: 0.25rem 0 0; font-size: var(--fs-sm); color: var(--c-text); }
.ps-rule { padding: 0.8rem 1rem; background: var(--c-surface); border: 1px dashed var(--c-border-strong); border-radius: 14px; }
.ps-rule p { margin: 0 0 0.5rem; font-size: var(--fs-sm); color: var(--c-text-muted); }
.ps-counts { display: flex; flex-wrap: wrap; gap: 0.4rem 0.8rem; margin: 0; padding: 0; list-style: none; }
.ps-counts li { display: inline-flex; align-items: center; gap: 0.4rem; font-size: var(--fs-xs); font-weight: 600; color: var(--c-text); }
.ps-counts i { width: 0.6rem; height: 0.6rem; background: var(--cc); border-radius: 3px; }
.ps-preview { display: flex; flex-direction: column; gap: 0.5rem; }
.ps-preview > header { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.5rem; }
.ps-count-pill { padding: 0.15rem 0.7rem; font-size: var(--fs-xs); font-weight: 800; color: #8a5a00; background: #fdefc9; border-radius: var(--radius-pill); }
.ps-count-pill.ok { color: #1d7a50; background: #e8f6ef; }
.ps-all-ok { display: flex; align-items: center; gap: 0.5rem; margin: 0; padding: 0.7rem 1rem; font-size: var(--fs-sm); font-weight: 600; color: #1d7a50; background: #e8f6ef; border-radius: 12px; }
.ps-pending { display: flex; flex-direction: column; gap: 0.4rem; margin: 0; padding: 0; list-style: none; transition: opacity var(--dur-1) var(--ease); }
.ps-pending.loading { opacity: 0.55; }
.ps-pending li { display: flex; align-items: center; gap: 0.8rem; padding: 0.55rem 0.8rem; background: var(--c-surface); border: 1px solid color-mix(in srgb, #e8a013 40%, var(--c-border)); border-left: 4px solid #e8a013; border-radius: 12px; }
.ps-pending li.ps-more { justify-content: center; font-size: var(--fs-xs); color: var(--c-text-muted); background: none; border: 1px dashed var(--c-border-strong); }
.ps-idle { display: flex; flex: none; flex-direction: column; align-items: center; width: 3.6rem; line-height: 1.1; color: #8a5a00; }
.ps-idle b { font-size: 1.25rem; font-variant-numeric: tabular-nums; }
.ps-idle small { font-size: 0.62rem; font-weight: 700; text-transform: uppercase; letter-spacing: 0.04em; }
.ps-pending-main { display: flex; flex-direction: column; min-width: 0; font-size: var(--fs-sm); }
.ps-pending-main b { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.ps-pending-main small { font-size: var(--fs-xs); color: var(--c-text-muted); }
.ps-mini-skeleton { display: grid; gap: 0.4rem; }
.ps-mini-skeleton i { display: block; height: 2.6rem; border-radius: 12px; background: linear-gradient(90deg, var(--c-surface-3), var(--c-surface-2), var(--c-surface-3)); background-size: 200% 100%; animation: ps-shimmer 1.2s linear infinite; }
.ps-send { display: flex; flex-direction: column; gap: 0.5rem; padding-top: 0.7rem; border-top: 1px solid var(--c-border); }
.ps-send > p { margin: 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.ps-send-actions { display: flex; flex-wrap: wrap; align-items: center; gap: 0.6rem; }
.ps-send-result { margin: 0; padding: 0.55rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; color: #1d7a50; background: #e8f6ef; border-radius: 12px; }
.ps-send-result.bad { color: #7a5200; background: #fdf3d6; }
.ps-stepper { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; }
.ps-stepper button { display: inline-flex; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; font: inherit; font-size: 1.1rem; font-weight: 700; color: var(--c-primary); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-primary-200); border-radius: 10px; }
.ps-stepper button:hover:not(:disabled) { color: #fff; background: var(--c-primary); }
.ps-stepper button:disabled { opacity: 0.4; cursor: default; }
.ps-stepper input { width: 4rem; padding: 0.4rem 0.3rem; font: inherit; font-size: 1rem; font-weight: 800; text-align: center; font-variant-numeric: tabular-nums; color: var(--c-ink); background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: 10px; }
.ps-stepper input:focus { border-color: var(--c-primary); box-shadow: var(--ring); outline: none; }
.ps-stepper span { font-size: var(--fs-xs); color: var(--c-text-faint); }

.ps-bar { position: sticky; bottom: 0.75rem; z-index: 5; display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.6rem 1rem; padding: 0.7rem 1rem; background: color-mix(in srgb, var(--c-surface) 92%, transparent); backdrop-filter: blur(10px); border: 1px solid var(--c-border); border-radius: 16px; box-shadow: 0 12px 28px -18px #15151570; transition: border-color var(--dur-2) var(--ease), box-shadow var(--dur-2) var(--ease); }
.ps-bar.dirty { border-color: #e8a013; box-shadow: 0 12px 28px -14px #e8a01399; }
.ps-bar-msg { display: inline-flex; align-items: center; gap: 0.5rem; font-size: var(--fs-sm); font-weight: 700; color: #8a5a00; }
.ps-bar-msg i { width: 0.55rem; height: 0.55rem; background: #e8a013; border-radius: 50%; animation: ps-pulse 1.6s ease-out infinite; }
.ps-bar-msg.ok { color: #1d7a50; }
.ps-bar-msg.muted { font-weight: 500; color: var(--c-text-faint); }
.ps-bar-actions { display: inline-flex; gap: 0.5rem; }
@keyframes ps-pulse { 0% { box-shadow: 0 0 0 0 #e8a01399; } 100% { box-shadow: 0 0 0 0.5rem #e8a01300; } }
@media (prefers-reduced-motion: reduce) { .ps-skeleton i, .ps-mini-skeleton i, .ps-bar-msg i { animation: none; } .ps-tile, .ps-card, .ps-switch { transition: none; } }
</style>
