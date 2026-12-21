import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import { Message, encodeMessage, parseMessage } from '../src/protocol/messages'

const lines = readFileSync(resolve(__dirname, '../../docs/protocol/examples.jsonl'), 'utf8')
  .split('\n')
  .filter((l) => l.trim() !== '')

describe('exemples partagés du protocole', () => {
  it.each(lines.map((l, i) => [i + 1, l] as const))('ligne %i est valide', (_n, line) => {
    const r = parseMessage(line)
    expect(r.ok, r.ok ? '' : r.error).toBe(true)
    if (r.ok) expect(r.msg).toEqual(JSON.parse(line)) // aucun champ perdu ni ajouté
  })

  it('couvre tous les types de message', () => {
    const declared = Message.options.map((o) => o.shape.t.value).sort()
    const covered = [...new Set(lines.map((l) => JSON.parse(l).t as string))].sort()
    expect(covered).toEqual(declared)
  })
})

describe('parseMessage', () => {
  it('refuse un type inconnu, un champ en trop et un JSON cassé', () => {
    expect(parseMessage('{"t":"nope","d":{}}').ok).toBe(false)
    expect(parseMessage('{"t":"key","d":{"n":1,"x":2}}').ok).toBe(false)
    expect(parseMessage('{"t":"key","d":{"n":5}}').ok).toBe(false)
    expect(parseMessage('pas du json').ok).toBe(false)
  })

  it('encode un message de l\'écran', () => {
    expect(encodeMessage({ t: 'key', d: { n: 2 } })).toBe('{"t":"key","d":{"n":2}}')
  })
})
