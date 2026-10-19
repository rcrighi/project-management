<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRouter } from 'vue-router'
import { container } from '@/infrastructure/di/container'
import logo from '../assets/logo.png'
import background from '../assets/plano-fundo.jpg'
import { useLogin } from '../composables/useLogin'
import { usePublicSettings } from '../composables/usePublicSettings'
import PreferencesMenu from '../components/PreferencesMenu.vue'
import { useI18n } from '../i18n'

const { tr } = useI18n()
const router = useRouter()
const { loading, error, info, submit, restoreEndpoint } = useLogin(container)
const { settings: publicSettings } = usePublicSettings(container)
const showPassword = computed(() => publicSettings.value.loginType !== 'Sso')
const showSso = computed(() => publicSettings.value.loginType !== 'Single')
const bgImage = computed(() => publicSettings.value.backgroundImageUrl || background)
const ssoNotice = ref('')
const login = ref('')
const password = ref('')

async function onSubmit() {
  if (await submit(login.value, password.value)) await router.push('/home')
}
</script>

<template>
  <div class="auth-page" :style="{ backgroundImage: `url(&quot;${bgImage}&quot;)` }">
    <PreferencesMenu variant="floating" />
    <form class="auth-card" novalidate data-test="login-form" @submit.prevent="onSubmit">
      <div class="brand-row">
        <img class="kronyx-logo" :src="logo" alt="Kronyx — Automate | Augment | Accelerate" />
        <div class="kronyx-product" data-test="product">{{ publicSettings.appName }}</div>
      </div>

      <p v-if="error" class="auth-status auth-status--erro" role="alert" data-test="error">{{ error }}</p>
      <p v-if="info" class="auth-status" data-test="info">{{ info }}</p>

      <template v-if="showPassword">
        <div class="form-group">
          <label for="login" class="form-label">{{ tr('login.login') }}</label>
          <input id="login" v-model="login" data-test="login" type="text" class="form-control" autocomplete="username" :disabled="loading" />
        </div>
        <div class="form-group">
          <label for="senha" class="form-label">{{ tr('login.password') }}</label>
          <input id="senha" v-model="password" data-test="password" type="password" class="form-control" autocomplete="current-password" :disabled="loading" />
        </div>

        <button type="submit" class="btn-brand" data-test="submit" :disabled="loading">
          {{ loading ? tr('login.authenticating') : tr('login.submit') }}
        </button>
        <div class="forgot-row">
          <a href="#" class="link-light" data-test="forgot" @click.prevent>{{ tr('login.forgot') }}</a>
        </div>

      </template>

      <div v-if="showPassword && showSso" class="auth-divider"><span>{{ tr('login.or') }}</span></div>

      <div v-if="showSso" class="sso-block" data-test="sso-block">
        <button v-for="p in publicSettings.ssoProviders" :key="p.id" type="button" class="btn-brand btn-brand--sso" data-test="sso-button" @click="ssoNotice = tr('login.ssoUnavailable', { name: p.name })">
          {{ tr('login.ssoWith', { name: p.name }) }}
        </button>
        <p v-if="!publicSettings.ssoProviders.length" class="auth-status">{{ tr('login.noSso') }}</p>
        <p v-if="ssoNotice" class="auth-status" data-test="sso-notice">{{ ssoNotice }}</p>
      </div>

      <div class="versao-block">
        <span class="versao">{{ tr('shell.version', { v: '1.0.0' }) }}</span>
        <a href="#" class="link-restaurar" data-test="restore" @click.prevent="restoreEndpoint">
          {{ tr('login.restore') }}
        </a>
      </div>
    </form>
  </div>
</template>

<style scoped>
.auth-page {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 100%;
  min-height: 100vh;
  padding: 3rem 1rem;
  box-sizing: border-box;
  font-family: 'Poppins', system-ui, sans-serif;
  font-size: 15px;
  line-height: 1.6;
  -webkit-font-smoothing: antialiased;
  background-color: #151515;
  background-position: 50%;
  background-repeat: no-repeat;
  background-size: cover;
}
.auth-card {
  width: 100%;
  max-width: 26rem;
  padding: 3rem 1.5rem;
  box-sizing: border-box;
  color: #fff;
  background: #14181c8c;
  border: 1px solid #ffffff26;
  border-radius: 0.75rem;
  box-shadow: 0 1rem 3rem #00000059;
  -webkit-backdrop-filter: blur(10px);
  backdrop-filter: blur(10px);
}
@media (min-width: 576px) {
  .auth-card { padding: 3rem; }
}
.brand-row { margin-bottom: 2rem; }
@media (min-width: 992px) {
  .brand-row { margin-bottom: 3rem; }
}
.kronyx-logo { display: block; width: 100%; max-width: 20rem; height: auto; margin: 0 auto; }
.kronyx-product {
  margin-top: 1.25rem;
  font-size: 0.8rem;
  font-weight: 500;
  letter-spacing: 0.12em;
  text-align: center;
  text-transform: uppercase;
  color: #d6b98c;
}
.form-group { margin-bottom: 1.5rem; }
.form-label { display: block; margin-bottom: 0.5rem; color: #ffffff80; }
.form-control {
  width: 100%;
  min-height: calc(1.5em + 0.75rem + 2px);
  padding: 0.375rem 0.75rem 0.375rem 0.1rem;
  box-sizing: border-box;
  font: inherit;
  font-size: 1rem;
  line-height: 1.5;
  color: #fff;
  background: transparent;
  border: none;
  border-bottom: 1px solid #ffffffb3;
  border-radius: 0;
  outline: none;
  transition: border-color 0.15s ease-in-out;
}
.form-control:focus { border-bottom-color: #d6b98c; }
.btn-brand {
  width: 100%;
  margin-bottom: 1rem;
  padding: 0.5rem 0.75rem;
  font: inherit;
  font-size: 1rem;
  font-weight: 700;
  color: #fff;
  cursor: pointer;
  background-color: #c65d3b;
  border: 1px solid #c65d3b;
  border-radius: 0.375rem;
  transition: background-color 0.15s ease-in-out, border-color 0.15s ease-in-out;
}
.btn-brand:hover, .btn-brand:focus { background-color: #a94a2b; border-color: #a94a2b; }
.btn-brand:disabled { opacity: 0.75; }
.forgot-row { text-align: center; }
.auth-divider { display: flex; align-items: center; gap: 0.75rem; margin: 1.25rem 0; font-size: 0.8rem; color: #fff6; }
.auth-divider::before, .auth-divider::after { content: ''; flex: 1; height: 1px; background: #ffffff26; }
.sso-block { display: flex; flex-direction: column; gap: 0.75rem; }
.btn-brand--sso { background-color: transparent; border-color: #ffffff59; margin-bottom: 0; }
.btn-brand--sso:hover, .btn-brand--sso:focus { background-color: #ffffff1a; border-color: #ffffffb3; }
.link-light { font-size: 0.875em; color: #fbfaf9; text-decoration: none; }
.link-light:hover { color: #fff; text-decoration: underline; }
.auth-status { margin: 0 0 1.5rem; font-size: 0.9rem; text-align: center; color: #ffffffb3; }
.auth-status--erro { color: #ff8a8a; }
.versao-block { display: flex; flex-direction: column; align-items: center; gap: 0.4rem; margin-top: 2rem; }
.versao { display: block; font-size: 0.8rem; text-align: center; color: #ffffff99; }
.link-restaurar { font-size: 0.72rem; color: #ffffff66; text-decoration: underline; }
.link-restaurar:hover { color: #ffffffb3; }
</style>
