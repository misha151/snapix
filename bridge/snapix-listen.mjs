#!/usr/bin/env node
// Слушатель Snapix для Claude Code. Claude запускает его в фоне (Monitor) по фразе «слушай Snapix»:
// каждый новый скрин, отправленный кнопкой «В Claude», — одна строка в stdout.
// Пока скрипт работает, он раз в несколько секунд обновляет listener.json — Snapix показывает «Claude на связи».
//
//   node snapix-listen.mjs            слушать новые скрины
//   node snapix-listen.mjs --last 3   показать последние N скринов и выйти
//
// Без зависимостей: только модули node.
import fs from 'node:fs'
import path from 'node:path'

const DIR = process.env.SNAPIX_INBOX ?? path.join(process.env.LOCALAPPDATA ?? '', 'Snapix', 'inbox')
const HEARTBEAT = path.join(DIR, 'listener.json')
const SCAN_MS = 700
const BEAT_MS = 4000
/** При старте показать ещё не прочитанные скрины не старше этого */
const BACKLOG_MS = 15 * 60 * 1000

const flat = (s) => String(s ?? '').replace(/\s+/g, ' ').trim()

const readJson = (file) => {
  try {
    return JSON.parse(fs.readFileSync(file, 'utf8'))
  } catch {
    return null
  }
}

const writeJson = (file, data) => {
  const tmp = `${file}.${process.pid}.tmp`
  fs.writeFileSync(tmp, JSON.stringify(data, null, 2))
  fs.renameSync(tmp, file)
}

const shotIds = () => {
  if (!fs.existsSync(DIR)) return []
  return fs
    .readdirSync(DIR)
    .filter((n) => n.endsWith('.json') && !n.endsWith('.reply.json') && n !== 'listener.json' && !n.includes('.tmp'))
    .map((n) => n.slice(0, -'.json'.length))
    .sort()
}

const describe = (s) =>
  `Скрин ${s.id} · окно «${flat(s.window) || '—'}» (${s.process || '?'}) · подпись: «${flat(s.caption) || '—'}» · ${s.width}×${s.height} · файл: ${s.image}`

const args = process.argv.slice(2)
const lastAt = args.indexOf('--last')
if (lastAt >= 0) {
  const n = Math.max(1, Number(args[lastAt + 1]) || 1)
  const ids = shotIds().slice(-n)
  if (ids.length === 0) console.log(`Скринов нет (${DIR})`)
  for (const id of ids) {
    const s = readJson(path.join(DIR, `${id}.json`))
    if (s) console.log(describe(s))
  }
  process.exit(0)
}

fs.mkdirSync(DIR, { recursive: true })

const beat = () => {
  try {
    writeJson(HEARTBEAT, { pid: process.pid, at: new Date().toISOString() })
  } catch {
    // не страшно — попробуем на следующем такте
  }
}

const stop = () => {
  try {
    const hb = readJson(HEARTBEAT)
    if (hb?.pid === process.pid) fs.unlinkSync(HEARTBEAT)
  } catch {}
  process.exit(0)
}
process.on('SIGINT', stop)
process.on('SIGTERM', stop)
process.on('SIGBREAK', stop)

const seen = new Set()
const now = Date.now()
for (const id of shotIds()) {
  const s = readJson(path.join(DIR, `${id}.json`))
  const fresh = s && s.status === 'new' && now - Date.parse(s.createdAt) < BACKLOG_MS
  if (!fresh) seen.add(id)
}

console.log(`Слушаю Snapix: ${DIR}`)
beat()
setInterval(beat, BEAT_MS)

const scan = () => {
  for (const id of shotIds()) {
    if (seen.has(id)) continue
    const file = path.join(DIR, `${id}.json`)
    const s = readJson(file)
    if (!s) continue // ещё пишется
    seen.add(id)
    console.log(describe(s))
    if (s.status === 'new') {
      try {
        writeJson(file, { ...s, status: 'seen' })
      } catch {}
    }
  }
}
scan()
setInterval(scan, SCAN_MS)
