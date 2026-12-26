import { createHash } from 'node:crypto'
import { realpath } from 'node:fs/promises'
import { dirname, join, relative, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

// No editable endpoint, credential name, input path, prompt or model parameter.
const REF = 'TUPIAN_API_KEY'
const ENDPOINT = 'https://ai.apizn.com/v1/images/edits'
const PLAN = '82a5064a2c9a4f4dc453ea4edd06c62fcdcb2bcd87e6f3210d172d87162278d4'
const OUT = 'my-mod/obj/dragon-five'
const SLOTS = [...'ABCDE']
const digest = bytes => createHash('sha256').update(bytes).digest('hex')
const absent = { kind: 'createIfAbsent' }

async function bounded(response, limit) {
  const parts = []
  let total = 0
  for await (const chunk of response.body) {
    total += chunk.byteLength
    if (total > limit) throw new Error('size')
    parts.push(chunk)
  }
  return Buffer.concat(parts)
}

async function decode(response, signal) {
  const bytes = await bounded(response, 46 * 1024 * 1024)
  const { data } = JSON.parse(bytes.toString('utf8'))
  if (!Array.isArray(data) || data.length !== 1) throw new Error('count')
  if (typeof data[0].b64_json === 'string' && data[0].b64_json) {
    return Buffer.from(data[0].b64_json, 'base64')
  }
  // Never forward auth to a download, follow a redirect, or disclose a signed URL.
  const url = new URL(data[0].url)
  if (url.origin !== new URL(ENDPOINT).origin || url.username || url.password) throw new Error('origin')
  const image = await fetch(url, { signal, redirect: 'error', credentials: 'omit' })
  if (!image.ok) throw new Error('download')
  return bounded(image, 32 * 1024 * 1024)
}

async function run(ctx, exec, action) {
  const session = exec.agent?.session
  if (!session || session.header?.parentSession || ctx.workingDirectory.host(session)) return '仅限本机项目主会话。'
  const cwd = ctx.workingDirectory.get(session)
  const packageDir = dirname(await realpath(fileURLToPath(import.meta.url)))
  if (relative(resolve(packageDir, '../../..'), await realpath(cwd))) return '请在安装此工具的蛊真人扩展包工作区使用。'
  const policy = ctx.sandboxPolicy.resolve({ session })
  const fs = ctx.fs
  const root = await fs.resolve(cwd)
  async function target(name) {
    const path = join(cwd, name)
    const t = await fs.resolve(path)
    if (!fs.contains(root, t) || relative(path, fs.processPath(t))) throw new Error('path')
    return t
  }
  const planBytes = await fs.readBytes(await target(`${OUT}/plan.json`), exec.signal, 32768)
  if (digest(planBytes) !== PLAN) return '盲测清单已变，已停止。请核对原批次，勿重新付费。'
  const plan = JSON.parse(Buffer.from(planBytes).toString('utf8'))
  const source = await fs.readBytes(await target('my-mod/assets/images/cards/JinLongGu.png'), exec.signal, 1048576)
  if (digest(source) !== plan.source || plan.endpoint !== ENDPOINT) return '底图或接口不一致，未请求。'
  const ready = (await ctx.credentials.describe(REF)).configured
  const listed = await Promise.all(Object.values(plan.slots).map(m => ctx.llm.isModelInCatalog('tupian', m)))
  const saved = [], uncertain = []
  for (const letter of SLOTS) {
    if (await fs.stat(await target(`${OUT}/${letter}.original`))) saved.push(letter)
    else if (await fs.stat(await target(`${OUT}/${letter}.sent`))) uncertain.push(letter)
  }
  const count = listed.filter(Boolean).length
  const state = `金龙蛊 · tupian 图片凭据${ready ? '已配置' : '未绑定'}，型号 ${count}/5，原图与清单匹配。返回 ${saved.join('、') || '无'}；待核对 ${uncertain.join('、') || '无'}。`
  if (action === 'status') return `${state} 本次只检查本地状态。`
  if (!SLOTS.includes(action) || !ready || count !== 5 || policy.mode === 'read-only') return `${state} 条件不满足，未发送。`
  if (saved.includes(action) || uncertain.length) return `${state} 已拦截重复或状态不明的请求，先核对智纽用量。`
  if (action !== SLOTS[saved.length]) return `${state} 请按 A 至 E 顺序逐张验图。`
  const model = plan.slots[action]
  const raw = await target(`${OUT}/${action}.original`)
  const sent = await target(`${OUT}/${action}.sent`)
  const body = new FormData()
  body.set('model', model)
  body.set('prompt', plan.prompt)
  body.set('response_format', 'b64_json')
  body.set('image', new Blob([source], {type: 'image/png'}), 'card.png')
  const auth = await ctx.credentials.resolve(REF)
  if (!auth?.value) return '图片凭据不可用，未请求。'
  const start = Date.now()
  const receipt = JSON.stringify({ model, plan: PLAN, start })
  await fs.writeText(sent, receipt, absent, exec.signal, policy)
  try {
    const signal = AbortSignal.any([exec.signal, AbortSignal.timeout(420000)])
    const response = await fetch(ENDPOINT, {
      method: 'POST', body, signal, redirect: 'error', credentials: 'omit',
      headers: { Authorization: `Bearer ${auth.value}` }
    })
    if (!response.ok) {
      await response.body?.cancel()
      return `${action}：智纽 HTTP ${response.status}，已锁定本次请求。请核对用量，勿重发。`
    }
    const data = await decode(response, signal)
    const kind = data.subarray(0, 12).toString('hex')
    if (!/^(89504e470d0a1a0a|ffd8ff|52494646.{8}57454250)/.test(kind) || data.length > 32 * 1024 * 1024) throw new Error('format')
    await fs.writeBytes(raw, data, absent, undefined, policy)
    return `${action} 已保存（${saved.length + 1}/5，用时 ${((Date.now()-start)/1000).toFixed(1)} 秒）。请用 tools/zhiniu-image-lab/bench.py 离线核图。`
  } catch {
    return `${action}：请求或图片保存未确认，已保留请求记录。先核对智纽用量，不自动重发。`
  }
}

export const inject = ['tools', 'credentials', 'llm', 'workingDirectory', 'sandboxPolicy', 'fs']
export function apply(ctx) {
  let active = false
  ctx.effect(() => ctx.tools.register({
    name: 'gzr_image_lab',
    description: '金龙蛊五模型盲测。status 只查本机绑定。须先取得用户付费授权，按 A–E 每次向智纽发送同一张底图及固定提示词，各限一次。先验首张，错误不重试。',
    parameters: { type:'object', properties:{ action:{ type:'string', enum:['status', ...SLOTS] } }, required:['action'], additionalProperties:false },
    output: { schema:{type:'string'}, render: (_, text) => [{type:'text', text}] },
    timeoutMs: 450000,
    isConcurrencySafe: () => false,
    async execute(args, exec) {
      if (active) return '已有一张正在处理，请勿并发。'
      active = true
      try { return await run(ctx, exec, args.action) }
      catch (err) {
        const code = ['FS_NOT_FOUND','FS_PERMISSION_DENIED','FS_NOT_OBSERVED'].includes(err?.code) ? err.code : 'CHECK'
        return `盲测预检未通过（${code}），请核对本机工作区、凭据绑定和离线清单。未发送。`
      } finally { active = false }
    }
  }))
}
