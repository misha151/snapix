#!/usr/bin/env node
// Ответ Claude в Snapix: у пользователя всплывает уведомление с текстом.
//
//   node snapix-reply.mjs <id|last> "текст" [--status working|done|question]
//
// working — «взял в работу», done — «готово» (по умолчанию), question — «Claude спрашивает».
import fs from 'node:fs'
import path from 'node:path'

const DIR = process.env.SNAPIX_INBOX ?? path.join(process.env.LOCALAPPDATA ?? '', 'Snapix', 'inbox')
const STATUSES = new Set(['working', 'done', 'question'])

const args = process.argv.slice(2)
let status = 'done'
const statusAt = args.indexOf('--status')
if (statusAt >= 0) {
  status = args[statusAt + 1]
  args.splice(statusAt, 2)
}
let [id, ...words] = args
const text = words.join(' ').trim()

if (!id || !text || !STATUSES.has(status)) {
  console.error('Использование: node snapix-reply.mjs <id|last> "текст" [--status working|done|question]')
  process.exit(2)
}

if (id === 'last') {
  const ids = fs.existsSync(DIR)
    ? fs.readdirSync(DIR).filter((n) => /^\d{8}-\d{6}-\d{3}\.json$/.test(n)).sort()
    : []
  if (ids.length === 0) {
    console.error(`В очереди нет скринов (${DIR})`)
    process.exit(1)
  }
  id = ids.at(-1).slice(0, -'.json'.length)
}

const shotFile = path.join(DIR, `${id}.json`)
if (!fs.existsSync(shotFile)) {
  console.error(`Скрин ${id} не найден в ${DIR}`)
  process.exit(1)
}

const write = (file, data) => {
  const tmp = `${file}.${process.pid}.tmp`
  fs.writeFileSync(tmp, JSON.stringify(data, null, 2))
  fs.renameSync(tmp, file)
}

write(path.join(DIR, `${id}.reply.json`), { id, text, status, at: new Date().toISOString() })
try {
  const shot = JSON.parse(fs.readFileSync(shotFile, 'utf8'))
  write(shotFile, { ...shot, status })
} catch {}
console.log(`Ответ на ${id} отправлен (${status})`)
