<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, reactive, ref, watch } from 'vue'
import { onMounted } from 'vue'
import type { LoginType, SsoProvider, SsoProviderInput, SsoProviderType } from '@/domain/settings/Settings'
import { validateBackgroundImage } from '@/domain/settings/SettingsRules'
import { container } from '@/infrastructure/di/container'
import background from '../assets/plano-fundo.jpg'
import ConfirmDialog from '../components/ConfirmDialog.vue'
import NotificationsPanel from '../components/NotificationsPanel.vue'
import AiAccountsPanel from '../components/AiAccountsPanel.vue'
import ScmConnectionsPanel from '../components/ScmConnectionsPanel.vue'
import FormField from '../components/FormField.vue'
import SettingsAccordion from '../components/SettingsAccordion.vue'
import SsoProviderModal from '../components/SsoProviderModal.vue'
import StatusBadge from '../components/StatusBadge.vue'
import ToggleSwitch from '../components/ToggleSwitch.vue'
import { useSettings } from '../composables/useSettings'
import AppShell from '../layouts/AppShell.vue'
const { tr, tl } = useI18n()

const s = useSettings(container)

const categories = [
  { id: 'general', label: tl('Geral'), description: tl('Identidade da aplicação.') },
  { id: 'login', label: 'Login', description: tl('Forma de autenticação, provedores de SSO, imagem de fundo e regras de segurança da tela de login.') },
  { id: 'notifications', label: tl('Notificações'), description: tl('Conta de e-mail (SMTP) usada para enviar as notificações do sistema.') },
  { id: 'ai', label: tl('Inteligência Artificial (IA)'), description: tl('Contas de provedores de IA (OpenAI, Claude, Gemini…) e IAs locais, como Ollama.') },
  { id: 'repositories', label: tl('Repositórios de código'), description: tl('Conexões com GitHub, GitLab, Bitbucket, Azure DevOps e servidores Git próprios.') },
] as const
type CategoryId = (typeof categories)[number]['id']
const active = ref<CategoryId>('general')
const current = computed(() => categories.find((c) => c.id === active.value)!)

const loginTypes: { value: LoginType; label: string }[] = [
  { value: 'Single', label: tl('Single — usuário e senha cadastrados no sistema') },
  { value: 'Sso', label: tl('SSO — autenticação via provedor externo') },
  { value: 'Both', label: tl('Ambos — usuário/senha ou SSO') },
]
const sessionOptions = [
  { value: 15, label: '15 minutos' }, { value: 30, label: '30 minutos' }, { value: 60, label: '1 hora' },
  { value: 240, label: '4 horas' }, { value: 480, label: '8 horas' },
]
const providerTypeLabels: Record<SsoProviderType, string> = {
  ActiveDirectory: tl('Active Directory'), MicrosoftEntraId: tl('Microsoft EntraID'), Federation: tl('Federação'),
}

const open = reactive({ type: true, image: false, sso: false, security: false })

// Rascunhos dos formulários, sincronizados com o que veio do servidor.
const general = reactive({ appName: '', supportEmail: '' })
const loginType = ref<LoginType>('Single')
const imageDraft = ref('')
const imageError = ref('')
const fileInput = ref<HTMLInputElement>()
const security = reactive({ requirePeriodicPasswordChange: false, passwordValidityDays: 90, maxLoginAttempts: 5, lockoutMinutes: 15, sessionExpirationMinutes: 30 })

watch(() => s.settings.value, (v) => {
  if (!v) return
  Object.assign(general, v.general)
  loginType.value = v.login.loginType
  imageDraft.value = v.login.backgroundImageUrl ?? ''
  Object.assign(security, v.login.security)
}, { immediate: true })

const previewSrc = computed(() => imageDraft.value || background)
const providers = computed(() => s.settings.value?.login.ssoProviders ?? [])

function pickImage() { fileInput.value?.click() }

function onFile(e: Event) {
  const input = e.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (!file) return
  imageError.value = ''
  try {
    validateBackgroundImage(file)
  } catch (err) {
    imageError.value = (err as Error).message
    return
  }
  const reader = new FileReader()
  reader.onload = () => { imageDraft.value = String(reader.result) }
  reader.onerror = () => { imageError.value = tl('Não foi possível ler a imagem.') }
  reader.readAsDataURL(file)
}

function removeImage() { imageDraft.value = ''; imageError.value = '' }

// Provedores de SSO
const modalOpen = ref(false)
const editing = ref<SsoProvider | null>(null)
const confirmTarget = ref<SsoProvider | null>(null)

function newProvider() { editing.value = null; s.error.value = ''; modalOpen.value = true }
function editProvider(p: SsoProvider) { editing.value = p; s.error.value = ''; modalOpen.value = true }

async function saveProvider(data: SsoProviderInput) {
  if (await s.saveProvider(editing.value?.id ?? null, data)) modalOpen.value = false
}

async function confirmDelete() {
  const target = confirmTarget.value
  if (!target) return
  if (await s.removeProvider(target.id)) {
    confirmTarget.value = null
    modalOpen.value = false
  }
}

function switchCategory(id: CategoryId) { active.value = id; s.error.value = ''; s.notice.value = '' }

onMounted(s.load)
</script>

<template>
  <AppShell active-nav="configuracoes">
    <section class="app-panel cfg">
      <header class="app-panel-header">
        <h1 class="app-panel-title">
          <span class="app-panel-icon">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="3" /><path d="M19.4 13.5a7.6 7.6 0 0 0 0-3l2-1.4-2-3.4-2.3.9a7.4 7.4 0 0 0-2.6-1.5L14 2.5h-4l-.5 2.6a7.4 7.4 0 0 0-2.6 1.5l-2.3-.9-2 3.4 2 1.4a7.6 7.6 0 0 0 0 3l-2 1.4 2 3.4 2.3-.9c.76.66 1.64 1.17 2.6 1.5l.5 2.6h4l.5-2.6a7.4 7.4 0 0 0 2.6-1.5l2.3.9 2-3.4-2-1.4z" /></svg>
          </span>
          {{ tr('settings.configuracoesDoSistema') }}
        </h1>
      </header>

      <div class="app-panel-body">
        <p v-if="s.loadError.value" class="cfgsis-erro" role="alert" data-test="load-error">{{ s.loadError.value }}</p>
        <p v-if="s.loading.value" class="cfgsis-status" data-test="loading">{{ tr('settings.carregandoConfiguracoes') }}</p>

        <div v-else-if="s.settings.value" class="cfgsis-layout">
          <aside class="cfgsis-categorias">
            <h2 class="cfgsis-categorias-titulo">{{ tr('settings.configuracoes') }}</h2>
            <p class="cfgsis-categorias-subtitulo">{{ tr('settings.ajusteAsPreferenciasGeraisDo') }}</p>
            <nav class="cfgsis-categorias-lista">
              <button v-for="c in categories" :key="c.id" type="button" class="cfgsis-categoria-item" :class="{ 'is-active': active === c.id }" :data-test="`category-${c.id}`" @click="switchCategory(c.id)">
                <span class="cfgsis-categoria-textos">
                  <span class="cfgsis-categoria-label">{{ c.label }}</span>
                  <span class="cfgsis-categoria-desc">{{ c.description }}</span>
                </span>
                <svg class="cfgsis-categoria-chevron" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M9 18l6-6-6-6" /></svg>
              </button>
            </nav>
          </aside>

          <section class="cfgsis-detail">
            <header class="cfgsis-detail-header">
              <span class="cfgsis-detail-icon">
                <svg v-if="active === 'general'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="3" /><path d="M19.4 13.5a7.6 7.6 0 0 0 0-3l2-1.4-2-3.4-2.3.9a7.4 7.4 0 0 0-2.6-1.5L14 2.5h-4l-.5 2.6a7.4 7.4 0 0 0-2.6 1.5l-2.3-.9-2 3.4 2 1.4a7.6 7.6 0 0 0 0 3l-2 1.4 2 3.4 2.3-.9c.76.66 1.64 1.17 2.6 1.5l.5 2.6h4l.5-2.6a7.4 7.4 0 0 0 2.6-1.5l2.3.9 2-3.4-2-1.4z" /></svg>
                <svg v-else-if="active === 'notifications'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 8a6 6 0 0 0-12 0c0 7-3 9-3 9h18s-3-2-3-9" /><path d="M13.7 21a2 2 0 0 1-3.4 0" /></svg>
                <svg v-else-if="active === 'ai'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3l1.9 5.1L19 10l-5.1 1.9L12 17l-1.9-5.1L5 10l5.1-1.9z" /><path d="M19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8z" /></svg>
                <svg v-else-if="active === 'repositories'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="6" cy="6" r="2.5" /><circle cx="6" cy="18" r="2.5" /><circle cx="18" cy="8" r="2.5" /><path d="M6 8.5v7" /><path d="M18 10.5c0 4-6 3-11 6" /></svg>
                <svg v-else width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="7.5" cy="15.5" r="4.5" /><path d="M10.6 12.4 20 3" /><path d="M16 7l3 3" /><path d="M13 4l3 3" /></svg>
              </span>
              <h3 class="cfgsis-detail-titulo">{{ current.label }}</h3>
            </header>
            <p class="cfgsis-detail-descricao">{{ current.description }}</p>
            <div class="cfgsis-detail-divider" />

            <p v-if="s.error.value && !modalOpen" class="cfgsis-erro" role="alert" data-test="error">{{ s.error.value }}</p>
            <p v-if="s.notice.value" class="cfgsis-ok" role="status" data-test="notice">{{ s.notice.value }}</p>

            <!-- GERAL -->
            <template v-if="active === 'general'">
              <div class="cfgsis-fields">
                <FormField :label="tr('settings.nomeDaAplicacao')" required>
                  <input v-model="general.appName" data-test="app-name" class="app-field-input" type="text" />
                </FormField>
                <FormField :label="tr('settings.eMailDeSuporte')">
                  <input v-model="general.supportEmail" data-test="support-email" class="app-field-input" type="email" :placeholder="tr('settings.suporteEmpresaCom')" />
                </FormField>
              </div>
              <div class="cfgsis-toolbar">
                <button type="button" class="app-btn app-btn--primary" data-test="save-general" :disabled="s.saving.value === 'general'" @click="s.saveGeneral({ ...general })">
                  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M19 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11l5 5v11a2 2 0 0 1-2 2z" /><path d="M17 21v-8H7v8" /><path d="M7 3v5h8" /></svg>
                  {{ s.saving.value === 'general' ? tl('Salvando...') : tl('Salvar alterações') }}
                </button>
              </div>
            </template>

            <!-- NOTIFICAÇÕES -->
            <NotificationsPanel v-else-if="active === 'notifications'" />

            <!-- INTELIGÊNCIA ARTIFICIAL -->
            <AiAccountsPanel v-else-if="active === 'ai'" />

            <!-- REPOSITÓRIOS DE CÓDIGO -->
            <ScmConnectionsPanel v-else-if="active === 'repositories'" />

            <!-- LOGIN -->
            <template v-else>
              <SettingsAccordion v-model:open="open.type" :title="tr('settings.tipoDeLogin')">
                <FormField :label="tr('settings.tipoDeLogin')">
                  <select v-model="loginType" data-test="login-type" class="app-field-select">
                    <option v-for="t in loginTypes" :key="t.value" :value="t.value">{{ t.label }}</option>
                  </select>
                </FormField>
                <p class="cfgsis-hint">{{ tr('settings.defineSeOAcessoE') }}</p>
                <div class="cfgsis-actions">
                  <button type="button" class="app-btn app-btn--primary" data-test="save-login-type" :disabled="s.saving.value === 'loginType'" @click="s.saveLoginType(loginType)">{{ s.saving.value === 'loginType' ? tl('Salvando...') : tl('Salvar tipo de login') }}</button>
                </div>
              </SettingsAccordion>

              <SettingsAccordion v-model:open="open.image" :title="tr('settings.imagemDeFundoDoLogin')">
                <div class="cfgsis-imagem-field">
                  <div class="cfgsis-imagem-preview"><img :src="previewSrc" alt="" data-test="image-preview" /></div>
                  <div class="cfgsis-imagem-acoes">
                    <input ref="fileInput" type="file" accept="image/jpeg,image/png,image/webp" class="cfgsis-imagem-input-oculto" data-test="image-input" @change="onFile" />
                    <button type="button" class="app-btn app-btn--outline" @click="pickImage">{{ tr('settings.escolherImagem') }}</button>
                    <button type="button" class="app-btn app-btn--danger" data-test="image-remove" @click="removeImage">{{ tr('settings.remover') }}</button>
                    <p class="cfgsis-hint">{{ tr('settings.jpgPngOuWebpAte') }}</p>
                    <p v-if="imageError" class="cfgsis-imagem-erro" data-test="image-error">{{ imageError }}</p>
                  </div>
                </div>
                <div class="cfgsis-actions">
                  <button type="button" class="app-btn app-btn--primary" data-test="save-image" :disabled="s.saving.value === 'background'" @click="s.saveBackground(loginType, imageDraft || null)">{{ s.saving.value === 'background' ? tl('Salvando...') : tl('Salvar imagem') }}</button>
                </div>
              </SettingsAccordion>

              <SettingsAccordion v-model:open="open.sso" :title="tr('settings.provedoresDeSso')" :badge="`${providers.length} provedores`">
                <div class="cfgsis-toolbar">
                  <button type="button" class="app-btn app-btn--outline" data-test="new-provider" @click="newProvider">{{ tr('settings.novoProvedor') }}</button>
                </div>
                <table v-if="providers.length" class="app-data-table" data-test="provider-table">
                  <thead><tr><th>{{ tr('common.nome') }}</th><th>{{ tr('common.tipo') }}</th><th>{{ tr('settings.status') }}</th><th class="col-actions" /></tr></thead>
                  <tbody>
                    <tr v-for="p in providers" :key="p.id" class="data-row" data-test="provider-row">
                      <td>{{ p.name }}</td>
                      <td>{{ providerTypeLabels[p.type] }}</td>
                      <td><StatusBadge :active="p.active" /></td>
                      <td class="col-actions">
                        <span class="row-actions">
                          <button type="button" class="row-action-btn row-action-btn--edit" :title="tr('common.editar')" data-test="edit-provider" @click="editProvider(p)">
                            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z" /></svg>
                          </button>
                          <button type="button" class="row-action-btn row-action-btn--delete" :title="tr('common.excluir')" data-test="delete-provider" @click="confirmTarget = p">
                            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /><path d="M10 11v6" /><path d="M14 11v6" /></svg>
                          </button>
                        </span>
                      </td>
                    </tr>
                  </tbody>
                </table>
                <p v-else class="cfgsis-empty" data-test="no-providers">{{ tr('settings.nenhumProvedorDeSsoCadastrado') }}</p>
              </SettingsAccordion>

              <SettingsAccordion v-model:open="open.security" :title="tr('settings.seguranca')">
                <div class="cfgsis-toggle-field">
                  <ToggleSwitch v-model="security.requirePeriodicPasswordChange" :label="tr('settings.exigirTrocaDeSenhaPeriodica')" />
                </div>
                <FormField :label="tr('settings.diasDeValidadeDaSenha')"><input v-model.number="security.passwordValidityDays" data-test="sec-validity" class="app-field-input" type="number" min="1" max="365" /></FormField>
                <FormField :label="tr('settings.maximoDeTentativasDeLogin')"><input v-model.number="security.maxLoginAttempts" data-test="sec-attempts" class="app-field-input" type="number" min="1" max="20" /></FormField>
                <FormField :label="tr('settings.minutosDeBloqueioAposExceder')"><input v-model.number="security.lockoutMinutes" data-test="sec-lockout" class="app-field-input" type="number" min="1" max="1440" /></FormField>
                <FormField :label="tr('settings.tempoDeExpiracaoDeSessao')">
                  <select v-model.number="security.sessionExpirationMinutes" data-test="sec-session" class="app-field-select">
                    <option v-for="o in sessionOptions" :key="o.value" :value="o.value">{{ o.label }}</option>
                  </select>
                </FormField>
                <div class="cfgsis-actions">
                  <button type="button" class="app-btn app-btn--primary" data-test="save-security" :disabled="s.saving.value === 'security'" @click="s.saveSecurity({ ...security })">{{ s.saving.value === 'security' ? tl('Salvando...') : tl('Salvar segurança') }}</button>
                </div>
              </SettingsAccordion>
            </template>
          </section>
        </div>
      </div>
    </section>

    <SsoProviderModal :open="modalOpen" :provider="editing" :saving="s.saving.value === 'provider'" :error="s.error.value" @close="modalOpen = false" @save="saveProvider" @delete="confirmTarget = editing" />
    <ConfirmDialog :open="confirmTarget !== null" :message="tr('settings.excluirOProvedorDeSso', { name: confirmTarget?.name })" detail="Usuários que autenticam por este provedor não conseguirão mais fazer login." :busy="s.saving.value === 'provider'" @cancel="confirmTarget = null" @confirm="confirmDelete" />
  </AppShell>
</template>

<style scoped>
.cfg { width: 100%; min-height: var(--view-h, calc(100vh - 10rem)); }
.app-panel { overflow: hidden; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.app-panel-header { display: flex; align-items: center; height: 3.5rem; padding: 0 var(--space-5); border-bottom: 1px solid var(--c-border); }
.app-panel-title { display: flex; align-items: center; gap: 0.7rem; margin: 0; font-size: var(--fs-display); font-weight: 700; letter-spacing: -0.01em; color: var(--c-primary); }
.app-panel-icon { display: inline-flex; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; color: var(--c-primary); background-color: var(--c-primary-50); border-radius: 50%; box-shadow: 0 0 0 5px #6e3f7514; }
.app-panel-body { padding: 1.5rem; }
.cfgsis-erro { margin: 0 0 1rem; padding: 0.75rem 1rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background-color: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-sm); }
.cfgsis-ok { margin: 0; padding: 0.6rem 1rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-success); background-color: var(--c-success-bg); border-radius: var(--radius-sm); }
.cfgsis-status { padding: 0 0.5rem; font-size: var(--fs-sm); color: var(--c-text-muted); }
.cfgsis-layout { display: flex; align-items: flex-start; gap: var(--space-5); }
.cfgsis-categorias { display: flex; flex: none; flex-direction: column; width: 21rem; padding: var(--space-5); background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); box-sizing: border-box; }
.cfgsis-categorias-titulo { margin: 0 0 0.25rem; font-size: var(--fs-h2); font-weight: 800; color: var(--c-ink); }
.cfgsis-categorias-subtitulo { margin: 0 0 var(--space-4); padding-bottom: var(--space-4); font-size: var(--fs-sm); color: var(--c-text-muted); border-bottom: 1px solid var(--c-border); }
.cfgsis-categorias-lista { display: flex; flex-direction: column; gap: 0.35rem; }
.cfgsis-categoria-item { display: flex; align-items: center; gap: 0.6rem; padding: 0.7rem 0.8rem; text-align: left; cursor: pointer; background: none; border: 1px solid transparent; border-radius: var(--radius-md); transition: background-color var(--dur-1) var(--ease), border-color var(--dur-1) var(--ease); }
.cfgsis-categoria-item:hover { background-color: var(--c-surface-2); }
.cfgsis-categoria-item:focus-visible { outline: none; box-shadow: var(--ring); }
.cfgsis-categoria-item.is-active { background-color: var(--c-primary-50); border-color: var(--c-primary-200); }
.cfgsis-categoria-item.is-active .cfgsis-categoria-label { color: var(--c-primary); }
.cfgsis-categoria-textos { display: flex; flex: auto; flex-direction: column; gap: 0.15rem; min-width: 0; }
.cfgsis-categoria-label { font-size: var(--fs-body); font-weight: 700; color: var(--c-ink); transition: color var(--dur-1) var(--ease); }
.cfgsis-categoria-desc { font-size: var(--fs-xs); line-height: 1.4; color: var(--c-text-muted); }
.cfgsis-categoria-chevron { flex: none; color: var(--c-text-faint); }
.cfgsis-detail { display: flex; flex: auto; flex-direction: column; gap: 1rem; min-width: 0; padding: var(--space-5); background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.cfgsis-detail > * { flex: none; }
.cfgsis-detail-header { display: flex; align-items: center; gap: 0.6rem; }
.cfgsis-detail-icon { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; color: var(--c-primary); background-color: var(--c-primary-50); border-radius: 50%; box-shadow: 0 0 0 5px #6e3f7514; }
.cfgsis-detail-titulo { margin: 0; font-size: var(--fs-h2); font-weight: 700; color: var(--c-primary); }
.cfgsis-detail-descricao { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.cfgsis-detail-divider { height: 1px; background-color: var(--c-border); }
.cfgsis-fields { display: flex; flex-direction: column; gap: var(--space-4); max-width: 32rem; }
.cfgsis-hint { margin: 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.cfgsis-imagem-field { display: flex; align-items: flex-start; gap: var(--space-4); }
.cfgsis-imagem-preview { flex-shrink: 0; width: 6rem; height: 6rem; overflow: hidden; background-color: var(--c-surface-2); border: 1px solid var(--c-border-strong); border-radius: var(--radius-sm); }
.cfgsis-imagem-preview img { width: 100%; height: 100%; object-fit: cover; }
.cfgsis-imagem-acoes { display: flex; flex-direction: column; align-items: flex-start; gap: var(--space-2); }
.cfgsis-imagem-input-oculto { display: none; }
.cfgsis-imagem-erro { margin: 0; font-size: var(--fs-xs); color: var(--c-danger); }
.cfgsis-empty { margin: 0; font-size: var(--fs-sm); color: var(--c-text-faint); }
.cfgsis-toolbar { display: flex; justify-content: flex-end; }
.cfgsis-actions { display: flex; justify-content: flex-end; }
.cfgsis-toggle-field { display: flex; align-items: center; padding: 0.4rem 0; }
.app-data-table { width: 100%; border-collapse: collapse; font-variant-numeric: tabular-nums; }
.app-data-table thead th { padding: 0.7rem 0.9rem; font-size: var(--fs-sm); font-weight: 700; text-align: left; white-space: nowrap; color: var(--c-primary); border-bottom: 1px solid var(--c-border); }
.app-data-table td { padding: 0.8rem 0.9rem; font-size: var(--fs-sm); vertical-align: middle; color: var(--c-text); border-bottom: 1px solid var(--c-border); }
.data-row:nth-child(odd) { background-color: var(--c-surface-2); }
.data-row:hover { background-color: var(--c-primary-50); }
.col-actions { width: 6rem; text-align: right; }
.row-actions { display: flex; justify-content: flex-end; gap: 0.5rem; }
.row-action-btn { display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; cursor: pointer; background-color: transparent; border: 1px solid transparent; border-radius: var(--radius-xs); transition: background-color var(--dur-1) var(--ease), border-color var(--dur-1) var(--ease), color var(--dur-1) var(--ease); }
.row-action-btn:focus-visible { outline: none; box-shadow: var(--ring); }
.row-action-btn--edit { color: var(--c-primary); border-color: var(--c-primary-200); }
.row-action-btn--edit:hover { color: var(--c-primary-600); background-color: var(--c-primary-50); border-color: var(--c-primary-600); }
.row-action-btn--delete { color: var(--c-danger-solid); border-color: var(--c-danger-border); }
.row-action-btn--delete:hover { color: var(--c-danger); background-color: var(--c-danger-bg); border-color: var(--c-danger); }
@media (max-width: 960px) { .cfgsis-layout { flex-direction: column; } .cfgsis-categorias { width: 100%; } .cfgsis-detail { width: 100%; box-sizing: border-box; } }
</style>
