#!/usr/bin/env node
// Sets up MR Multiplayer Tabletop on your Edgegap account with API v3, no dashboard steps:
//   registry -> short-lived push credentials -> docker build + push of the server build -> app
//   -> Server Browser (create, start) -> app version (with the Server Browser URL + server token)
//   -> Matchmaker (create, start) -> URLs + tokens.
//
//   export EDGEGAP_API_TOKEN="token <your API token>"   # Edgegap dashboard > Account > API tokens
//   node scripts/edgegap-setup.mjs
//
// Build the server first (Tools > Edgegap Server Hosting > Build, or EdgegapPluginBuild.BuildServer): the image
// uses the plugin's own Dockerfile and the result in Builds/EdgegapServer.
// Options (env fallback): --app (EDGEGAP_APP, default mr-tabletop), --name instance name for both services
// (EDGEGAP_NAME, default mr-tabletop), --version tag (default UTC YYYYMMDD-HHMM), --skip-image (reuse --version,
// no docker), --image-only (stop after the push), --dockerfile path, --delete (stop + remove both instances).
// Idempotent: reuses the registry, the app and instances with the same name. URLs and tokens are printed only,
// never written to tracked files. Needs Node.js 22 and Docker (unless --skip-image).
import { spawnSync } from 'node:child_process'
import { readFile, readdir } from 'node:fs/promises'
import { existsSync } from 'node:fs'
import { parseArgs } from 'node:util'
import { fileURLToPath } from 'node:url'

const { values } = parseArgs({
  options: {
    app: { type: 'string', default: process.env.EDGEGAP_APP ?? 'mr-tabletop' },
    name: { type: 'string', default: process.env.EDGEGAP_NAME ?? 'mr-tabletop' },
    version: { type: 'string' },
    dockerfile: { type: 'string' },
    'skip-image': { type: 'boolean', default: false },
    'image-only': { type: 'boolean', default: false },
    delete: { type: 'boolean', default: false },
  },
})
if (!process.env.EDGEGAP_API_TOKEN) throw new Error('Set EDGEGAP_API_TOKEN (the value starts with "token ").')
let auth = process.env.EDGEGAP_API_TOKEN
if (!/^(token|Bearer) /.test(auth)) auth = `token ${auth}`

const ROOT = fileURLToPath(new URL('..', import.meta.url))
const API = 'https://api.edgegap.com'
const MM = `${API}/v3/managed-services/matchmaking`
const SB = `${API}/v3/managed-services/server-browser`
const MM_SERVICE_VERSION = '3.3.3'
const SB_SERVICE_VERSION = '1.3.1'
const sleep = (ms) => new Promise((r) => setTimeout(r, ms))
const ICON = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=='

async function api(method, url, body, okCodes = []) {
  let res
  for (let attempt = 0; ; attempt++) {
    res = await fetch(url.startsWith('http') ? url : API + url, {
      method,
      headers: { authorization: auth, 'content-type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
    if (res.status !== 429 || attempt >= 6) break
    await sleep((Number(res.headers.get('retry-after')) || 5) * 1000)
  }
  const text = await res.text()
  if (!res.ok && !okCodes.includes(res.status)) throw new Error(`${method} ${url.replace(API, '')} -> ${res.status} ${text}`)
  return { status: res.status, data: text ? JSON.parse(text) : {} }
}

const findInstance = async (base) =>
  ((await api('GET', `${base}/instances?limit=100`)).data.data ?? []).find((i) => i.name === values.name)

async function removeInstance(base, label) {
  const inst = await findInstance(base)
  if (!inst) return console.log(`${label} '${values.name}' not found`)
  if (inst.status !== 'stopped') {
    await api('POST', `${base}/instances/${inst.id}/stop`, undefined, [409])
    for (let i = 0; i < 60 && (await api('GET', `${base}/instances/${inst.id}`)).data.status !== 'stopped'; i++) await sleep(5000)
  }
  await api('DELETE', `${base}/instances/${inst.id}`)
  console.log(`${label} '${values.name}' deleted`)
}

async function startAndAccess(base, inst, label) {
  if (inst.status !== 'running') await api('POST', `${base}/instances/${inst.id}/start`, undefined, [409])
  let access = {}
  for (let i = 0; i < 72 && !access.url; i++) {
    access = (await api('GET', `${base}/instances/${inst.id}/access`)).data
    if (!access.url) await sleep(5000)
  }
  if (!access.url) throw new Error(`the ${label} did not start in time (free instances need a free slot: 3 per organization)`)
  return access
}

async function createFromConfig(base, file, extra, label) {
  let inst = await findInstance(base)
  if (inst) {
    console.log(`${label} '${values.name}' reused (its config is unchanged; --delete first to apply a new one)`)
    return inst
  }
  const doc = JSON.parse(await readFile(new URL(`../edgegap/${file}`, import.meta.url), 'utf8'))
  const body = await extra(doc)
  inst = (await api('POST', `${base}/instances`, body)).data
  console.log(`${label} '${values.name}' created`)
  return inst
}

if (values.delete) {
  await removeInstance(MM, 'matchmaker')
  await removeInstance(SB, 'server browser')
  process.exit(0)
}

const tag = values.version ?? new Date().toISOString().replace(/[-:]/g, '').replace(/^(\d{8})T(\d{4}).*/, '$1-$2')

// 1. Registry (POST is idempotent and takes no body)
const reg = (await api('POST', '/v3/container-registry')).data
const host = reg.registry_host
const project = reg.project
console.log(`registry: ${host}/${project}`)

// 2. App (409 = it exists)
await api('POST', '/v1/app', { name: values.app, is_active: true, image: ICON }, [409])
console.log(`app: ${values.app}`)

// 3. Build the image from the server build, push with short-lived credentials
if (!values['skip-image']) {
  const run = (cmd, args, input) => {
    const r = spawnSync(cmd, args, { input, cwd: ROOT, stdio: [input ? 'pipe' : 'inherit', 'inherit', 'inherit'] })
    if (r.status !== 0) throw new Error(`${cmd} ${args[0]} failed`)
  }
  if (!existsSync(new URL('../Builds/EdgegapServer/ServerBuild', import.meta.url)))
    throw new Error('Builds/EdgegapServer/ServerBuild not found: build the server first (see the header of this script).')
  let dockerfile = values.dockerfile
  if (!dockerfile) {
    const cache = new URL('../Library/PackageCache/', import.meta.url)
    const pkg = (await readdir(cache)).find((d) => d.startsWith('com.edgegap.unity-servers-plugin'))
    if (pkg) dockerfile = fileURLToPath(new URL(`${pkg}/Editor/Dockerfile`, cache))
  }
  if (!dockerfile || !existsSync(dockerfile)) throw new Error("Dockerfile not found: open the project once in Unity so the Edgegap plugin is imported, or pass --dockerfile <the plugin's Editor/Dockerfile>.")
  const image = `${host}/${project}/${values.app}:${tag}`
  run('docker', ['build', '--platform', 'linux/amd64', '-t', image, '-f', dockerfile, '.'])
  let pushed = false
  for (let attempt = 1; attempt <= 4 && !pushed; attempt++) {
    const cred = (await api('POST', '/v3/container-registry/short-lived-credentials', { label: 'mr-tabletop-setup' })).data
    try {
      run('docker', ['login', host, '--username', cred.username, '--password-stdin'], cred.secret)
      run('docker', ['push', image])
      pushed = true
    } catch (e) {
      if (attempt === 4) throw e
      console.log(`push attempt ${attempt} failed, retrying with a fresh credential`)
      await sleep(5000)
    } finally {
      await api('DELETE', `/v3/container-registry/short-lived-credentials/${cred.id}`, undefined, [404]).catch(() => {})
      spawnSync('docker', ['logout', host], { stdio: 'ignore' })
    }
  }
}
if (values['image-only']) process.exit(console.log(`image pushed: ${values.app}:${tag}`) ?? 0)

// 4. Server Browser from edgegap/server-browser.json (free tier)
const sbInst = await createFromConfig(SB, 'server-browser.json', (doc) => ({
  name: values.name, description: doc.description, config: doc.config, tier: 'free', location: null, service_version: SB_SERVICE_VERSION,
}), 'server browser')
const sb = await startAndAccess(SB, sbInst, 'server browser')

// 5. App version for that image, with the Server Browser URL and server token for the table servers (409 = exists: update it)
const version = {
  name: tag, is_active: true, docker_repository: host, registry_profile: 'Edgegap',
  docker_image: `${project}/${values.app}`, docker_tag: tag,
  req_cpu: 1024, req_memory: 2048, req_video: 0, max_duration: 60, restart_policy: 'never',
  envs: [
    { key: 'SB_BASE_URL', value: sb.url, is_hidden: false },
    { key: 'SB_SERVER_TOKEN', value: sb.server_token, is_hidden: true },
  ],
  ports: [{ name: 'gameport', port: 7777, protocol: 'UDP', to_check: true, tls_upgrade: false }],
}
const created = await api('POST', `/v1/app/${values.app}/version`, version, [409])
if (created.status === 409) {
  const { registry_profile, ...patch } = version
  await api('PATCH', `/v1/app/${values.app}/version/${tag}`, patch)
}
console.log(`app version: ${tag}`)

// 6. Matchmaker from edgegap/matchmaker-config.json (free tier), pointing at the app and version above
const mmInst = await createFromConfig(MM, 'matchmaker-config.json', (doc) => {
  for (const p of Object.values(doc.profiles)) p.application = { name: values.app, version: tag }
  return { name: values.name, description: 'MR Multiplayer Tabletop', config: doc, tier: 'free', location: null, service_version: MM_SERVICE_VERSION }
}, 'matchmaker')
const mm = await startAndAccess(MM, mmInst, 'matchmaker')

console.log(`\nMatchmaker URL:            ${mm.url}`)
console.log(`Matchmaker token:          ${mm.token}`)
console.log(`Server Browser URL:        ${sb.url}`)
console.log(`Server Browser client token: ${sb.client_token}`)
console.log('\nPut them in Assets/Edgegap/Resources/EdgegapSettings.asset locally (do not commit them), or pass them to a desktop client:')
console.log('  -edgegapMatchmakerUrl <url> -edgegapAuthToken <token> -edgegapServerBrowserUrl <url> -edgegapServerBrowserToken <client token>')
