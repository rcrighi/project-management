<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, onMounted, ref } from 'vue'
import { SECURITY_OPTIONS, SMTP_PRESETS, accountSummary } from '@/domain/notifications/Notification'
import { container } from '@/infrastructure/di/container'
import { useNotificationSettings } from '../composables/useNotificationSettings'
import FormField from './FormField.vue'
import ToggleSwitch from './ToggleSwitch.vue'
const { tr, tl } = useI18n()

const n = useNotificationSettings(container)
const showPassword = ref(false)
const testTo = ref('')
const activePreset = ref('')

onMounted(n.load)

const hint = computed(() => SECURITY_OPTIONS.find((o) => o.value === n.form.security)!.hint)
const presetNote = computed(() => SMTP_PRESETS.find((p) => p.id === activePreset.value)?.note ?? '')
const keepsPassword = computed(() => n.saved.value.hasPassword && !n.form.password && !n.form.clearPassword)

function applyPreset(id: string) {
  const p = SMTP_PRESETS.find((x) => x.id === id)!
  activePreset.value = id
  n.usePreset(p)
}

function pickSecurity(value: typeof n.form.security, port: number) {
  // Troca a porta junto, apenas se ela ainda for a padrão da segurança anterior.
  const standard = SECURITY_OPTIONS.map((o) => o.port)
  if (standard.includes(Number(n.form.port))) n.form.port = port
  n.form.security = value
}

function clearPassword() { n.form.clearPassword = true; n.form.password = '' }
function typePassword(e: Event) { n.form.password = (e.target as HTMLInputElement).value; n.form.clearPassword = false }
const sendTest = () => n.test(testTo.value)
</script>

<template>
  <div class="np" data-test="notifications-panel">
    <p v-if="n.loading.value" class="np-status" data-test="notif-loading">{{ tr('notificationsPanel.carregandoNotificacoes') }}</p>

    <template v-else>
      <p v-if="n.error.value" class="np-erro" role="alert" data-test="notif-error">{{ n.error.value }}</p>
      <p v-if="n.notice.value" class="np-ok" role="status" data-test="notif-notice">{{ n.notice.value }}</p>

      <section class="np-hero" :class="{ on: n.form.enabled }">
        <span class="np-hero-ico" aria-hidden="true">
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="2" y="4" width="20" height="16" rx="2" /><path d="m22 7-10 6L2 7" /></svg>
        </span>
        <div class="np-hero-text">
          <b>{{ tr('notificationsPanel.envioDeNotificacoesPorE') }}</b>
          <small data-test="notif-summary">{{ accountSummary(n.saved.value) }}</small>
        </div>
        <span class="np-pill" :class="n.saved.value.enabled ? 'np-pill--on' : 'np-pill--off'" data-test="notif-status">{{ n.saved.value.enabled ? tl('Ativo') : tl('Desativado') }}</span>
        <ToggleSwitch v-model="n.form.enabled" :label="n.form.enabled ? tl('Ativado') : tl('Desativado')" />
      </section>

      <section class="np-card">
        <h4>{{ tr('notificationsPanel.contaSmtp') }}</h4>
        <div class="np-presets" role="group" :aria-label="tr('notificationsPanel.provedoresComuns')">
          <span class="np-presets-label">{{ tr('notificationsPanel.preencherCom') }}</span>
          <button v-for="p in SMTP_PRESETS" :key="p.id" type="button" class="np-chip" :class="{ on: activePreset === p.id }" :data-test="`preset-${p.id}`" @click="applyPreset(p.id)">{{ p.label }}</button>
        </div>
        <p v-if="presetNote" class="np-note" data-test="preset-note">{{ presetNote }}</p>

        <div class="np-grid np-grid--server">
          <FormField :label="tr('notificationsPanel.servidorSmtp')" :required="n.form.enabled">
            <input v-model="n.form.host" data-test="smtp-host" class="app-field-input" type="text" maxlength="255" :placeholder="tr('notificationsPanel.smtpEmpresaCom')" autocomplete="off" />
          </FormField>
          <FormField :label="tr('notificationsPanel.porta')" required>
            <input v-model.number="n.form.port" data-test="smtp-port" class="app-field-input" type="number" min="1" max="65535" />
          </FormField>
        </div>

        <div>
          <span class="np-label">{{ tr('notificationsPanel.segurancaDaConexao') }}</span>
          <div class="np-seg" role="radiogroup" :aria-label="tr('notificationsPanel.segurancaDaConexao')">
            <button v-for="o in SECURITY_OPTIONS" :key="o.value" type="button" role="radio" :aria-checked="n.form.security === o.value" class="np-seg-btn" :class="{ on: n.form.security === o.value }" :data-test="`security-${o.value}`" @click="pickSecurity(o.value, o.port)">{{ o.label }}</button>
          </div>
          <small class="np-hint" data-test="security-hint">{{ hint }}</small>
        </div>
      </section>

      <section class="np-card">
        <h4>{{ tr('notificationsPanel.autenticacao') }}</h4>
        <div class="np-grid">
          <FormField :label="tr('notificationsPanel.usuario')">
            <input v-model="n.form.username" data-test="smtp-user" class="app-field-input" type="text" maxlength="200" :placeholder="tr('notificationsPanel.usuarioEmpresaCom')" autocomplete="off" />
          </FormField>
          <FormField :label="tr('notificationsPanel.senha')">
            <div class="np-pass">
              <input :value="n.form.password" data-test="smtp-password" class="app-field-input" :type="showPassword ? 'text' : 'password'" :placeholder="keepsPassword ? '•••••••• (senha salva)' : n.form.clearPassword ? tl('Senha será removida ao salvar') : tl('Senha ou senha de aplicativo')" autocomplete="new-password" @input="typePassword" />
              <button type="button" class="np-eye" :aria-label="showPassword ? tl('Ocultar senha') : tl('Mostrar senha')" data-test="toggle-password" @click="showPassword = !showPassword">
                <svg v-if="!showPassword" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z" /><circle cx="12" cy="12" r="3" /></svg>
                <svg v-else width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 3l18 18" /><path d="M10.6 6.1A10 10 0 0 1 12 5c6.4 0 10 7 10 7a17 17 0 0 1-3.2 4.2M6.6 6.6C3.6 8.4 2 12 2 12s3.6 7 10 7a9.7 9.7 0 0 0 4.4-1" /></svg>
              </button>
            </div>
          </FormField>
        </div>
        <p class="np-hint">
          <template v-if="keepsPassword">{{ tr('notificationsPanel.haUmaSenhaGuardadaCifrada') }}
            <button type="button" class="np-link" data-test="clear-password" @click="clearPassword">{{ tr('notificationsPanel.removerSenha') }}</button></template>
          <template v-else-if="n.form.clearPassword">{{ tr('notificationsPanel.aSenhaGuardadaSeraRemovida') }}</template>
          <template v-else>{{ tr('notificationsPanel.aSenhaEGuardadaCifrada') }}</template>
        </p>
      </section>

      <section class="np-card">
        <h4>{{ tr('notificationsPanel.remetente') }}</h4>
        <div class="np-grid">
          <FormField :label="tr('notificationsPanel.nomeDoRemetente')">
            <input v-model="n.form.fromName" data-test="smtp-from-name" class="app-field-input" type="text" maxlength="100" :placeholder="tr('notificationsPanel.kronyx')" />
          </FormField>
          <FormField :label="tr('notificationsPanel.eMailDoRemetente')" :required="n.form.enabled">
            <input v-model="n.form.fromEmail" data-test="smtp-from-email" class="app-field-input" type="email" maxlength="200" :placeholder="tr('notificationsPanel.notificacoesEmpresaCom')" />
          </FormField>
        </div>
      </section>

      <section class="np-card np-test" :class="{ 'is-ok': n.testResult.value?.sent, 'is-fail': n.testResult.value && !n.testResult.value.sent }">
        <h4>{{ tr('notificationsPanel.testarEnvio') }}</h4>
        <p class="np-hint">{{ tr('notificationsPanel.enviaUmEMailDe') }}</p>
        <div class="np-test-row">
          <input v-model="testTo" data-test="test-to" class="app-field-input" type="email" :placeholder="tr('notificationsPanel.seuEmailEmpresaCom')" :aria-label="tr('notificationsPanel.eMailDeDestinoDo')" @keydown.enter.prevent="sendTest" />
          <button type="button" class="app-btn app-btn--outline" data-test="send-test" :disabled="n.testing.value" @click="sendTest">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M22 2 11 13" /><path d="M22 2 15 22l-4-9-9-4z" /></svg>
            {{ n.testing.value ? tl('Enviando...') : tl('Enviar e-mail de teste') }}
          </button>
        </div>
        <p v-if="n.testResult.value" class="np-result" :class="n.testResult.value.sent ? 'np-result--ok' : 'np-result--fail'" :role="n.testResult.value.sent ? 'status' : 'alert'" data-test="test-result">
          {{ n.testResult.value.sent ? '✓' : '✕' }} {{ n.testResult.value.message }}
        </p>
      </section>

      <div class="np-footer">
        <span v-if="n.dirty.value" class="np-dirty" data-test="notif-dirty">{{ tr('notificationsPanel.alteracoesNaoSalvas') }}</span>
        <button type="button" class="app-btn app-btn--primary" data-test="save-notifications" :disabled="n.saving.value" @click="n.save()">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M19 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11l5 5v11a2 2 0 0 1-2 2z" /><path d="M17 21v-8H7v8" /><path d="M7 3v5h8" /></svg>
          {{ n.saving.value ? tl('Salvando...') : tl('Salvar alterações') }}
        </button>
      </div>
    </template>
  </div>
</template>

<style scoped>
.np { display: flex; flex-direction: column; gap: 1rem; }
.np-status { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.np-erro, .np-ok { margin: 0; padding: 0.55rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; border-radius: var(--radius-sm); }
.np-erro { color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); }
.np-ok { color: var(--c-success); background: var(--c-success-bg); }

.np-hero { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem 1rem; padding: 1rem 1.15rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: 18px; transition: background var(--dur-2) var(--ease), border-color var(--dur-2) var(--ease); }
.np-hero.on { background: linear-gradient(135deg, var(--c-success-bg), var(--c-surface)); border-color: var(--t-ok-bd); }
.np-hero-ico { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.8rem; height: 2.8rem; color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border-radius: 14px; box-shadow: 0 10px 18px -10px var(--c-primary); }
.np-hero.on .np-hero-ico { background: linear-gradient(135deg, #1f8f5f, #2e9e6b); box-shadow: 0 10px 18px -10px #1f8f5f; }
.np-hero-text { display: flex; flex: 1 1 14rem; flex-direction: column; min-width: 0; line-height: 1.3; }
.np-hero-text b { color: var(--c-ink); }
.np-hero-text small { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; color: var(--c-text-muted); }
.np-pill { padding: 0.2rem 0.7rem; font-size: var(--fs-xs); font-weight: 800; letter-spacing: 0.04em; text-transform: uppercase; border-radius: var(--radius-pill); }
.np-pill--on { color: var(--c-success); background: var(--c-success-bg); }
.np-pill--off { color: var(--c-text-muted); background: var(--c-surface-3); }

.np-card { display: flex; flex-direction: column; gap: 0.9rem; padding: 1.1rem 1.25rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 18px; box-shadow: var(--shadow-xs); }
.np-card h4 { margin: 0; font-size: 0.72rem; font-weight: 800; letter-spacing: 0.08em; text-transform: uppercase; color: var(--c-primary); }
.np-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 1rem; }
.np-grid--server { grid-template-columns: 1fr 9rem; }
.np-label { display: block; margin-bottom: var(--space-2); font-size: var(--fs-sm); font-weight: 600; color: var(--c-text); }
.np-hint { margin: 0.35rem 0 0; font-size: 0.78rem; line-height: 1.4; color: var(--c-text-muted); }
.np-note { margin: -0.3rem 0 0; padding: 0.45rem 0.7rem; font-size: 0.78rem; color: var(--t-warn-fg); background: var(--t-warn-bg); border-radius: 10px; }

.np-presets { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; }
.np-presets-label { margin-right: 0.2rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); }
.np-chip { padding: 0.28rem 0.8rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.np-chip:hover { color: var(--c-primary); border-color: var(--c-primary-200); background: var(--c-primary-50); }
.np-chip.on { color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border-color: transparent; }
.np-chip:focus-visible { outline: none; box-shadow: var(--ring); }

.np-seg { display: inline-flex; padding: 3px; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.np-seg-btn { padding: 0.4rem 1rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 0; border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.np-seg-btn.on { color: var(--c-primary); background: var(--c-surface); box-shadow: var(--shadow-xs); }
.np-seg-btn:focus-visible { outline: none; box-shadow: var(--ring); }

.np-pass { position: relative; }
.np-pass .app-field-input { padding-right: 2.6rem; }
.np-eye { position: absolute; top: 50%; right: 0.4rem; display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: var(--c-text-muted); cursor: pointer; background: none; border: none; border-radius: 50%; transform: translateY(-50%); }
.np-eye:hover { color: var(--c-primary); background: var(--c-primary-50); }
.np-link { padding: 0; margin-left: 0.4rem; font: inherit; font-size: inherit; font-weight: 700; color: var(--c-danger-solid, var(--c-danger)); cursor: pointer; background: none; border: none; }
.np-link:hover { text-decoration: underline; }

.np-test { transition: border-color var(--dur-2) var(--ease), background var(--dur-2) var(--ease); }
.np-test.is-ok { border-color: var(--t-ok-bd); background: linear-gradient(135deg, var(--c-success-bg), var(--c-surface)); }
.np-test.is-fail { border-color: var(--c-danger-border); background: linear-gradient(135deg, var(--c-danger-bg), var(--c-surface)); }
.np-test .np-hint { margin: -0.5rem 0 0; }
.np-test-row { display: flex; flex-wrap: wrap; gap: 0.6rem; }
.np-test-row .app-field-input { flex: 1 1 16rem; min-width: 0; }
.np-result { margin: 0; font-size: var(--fs-sm); font-weight: 600; line-height: 1.4; }
.np-result--ok { color: var(--c-success); }
.np-result--fail { color: var(--c-danger); }

.np-footer { display: flex; align-items: center; justify-content: flex-end; gap: 1rem; }
.np-dirty { font-size: var(--fs-xs); font-weight: 700; color: var(--t-warn-fg); }
@media (max-width: 640px) { .np-grid, .np-grid--server { grid-template-columns: 1fr; } }
</style>
