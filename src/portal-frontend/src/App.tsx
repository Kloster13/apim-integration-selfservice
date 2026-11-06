import { useEffect, useState } from 'react'
import { createOrder, getListOfIntegrations, getNextQuestion } from './apiService'
import { QuestionType } from './types'
import type { FlowState, IntegrationSummary, QuestionAnswer } from './types'

const REQUESTED_BY = 'test-user@test.com' // hardcoded for demonstration

type SummaryLine = { question: string; value: string }

function App() {
  const [integrations, setIntegrations] = useState<IntegrationSummary[]>([])
  const [selectedId, setSelectedId] = useState('')
  const [answers, setAnswers] = useState<QuestionAnswer[]>([])
  const [summary, setSummary] = useState<SummaryLine[]>([])
  const [flow, setFlow] = useState<FlowState | null>(null)
  const [text, setText] = useState('')
  const [picked, setPicked] = useState<string[]>([])
  const [error, setError] = useState<string | null>(null)
  const [ordered, setOrdered] = useState(false)

  useEffect(() => {
    getListOfIntegrations()
      .then(setIntegrations)
      .catch((e: Error) => setError(e.message))
  }, [])

  // Sends all answers so far; the backend replies with the next unanswered question.
  async function send(integrationId: string, all: QuestionAnswer[], lines: SummaryLine[]) {
    try {
      setError(null)
      setFlow(await getNextQuestion({ integrationId, requestedBy: REQUESTED_BY, answers: all }))
      setAnswers(all)
      setSummary(lines)
      setText('')
      setPicked([])
      setOrdered(false)
    } catch (e) {
      setError((e as Error).message)
    }
  }

  function start(id: string) {
    setSelectedId(id)
    send(id, [], [])
  }

  function submit() {
    const q = flow?.nextQuestion
    if (!q) return
    const isText = q.questionType === QuestionType.TextInput
    const given: QuestionAnswer[] = isText
      ? [{ questionId: q.id, answerId: null, answerValue: text }]
      : picked.map((id) => ({ questionId: q.id, answerId: id, answerValue: null }))
    const value = isText
      ? text
      : q.options.filter((o) => picked.includes(o.id)).map((o) => o.label).join(', ')
    send(selectedId, [...answers, ...given], [...summary, { question: q.text, value }])
  }

  async function confirm() {
    try {
      setError(null)
      await createOrder({ integrationId: selectedId, requestedBy: REQUESTED_BY, answers })
      setOrdered(true)
    } catch (e) {
      setError((e as Error).message)
    }
  }

  const q = flow?.nextQuestion

  return (
    <div>
      <select value={selectedId} onChange={(e) => start(e.target.value)}>
        <option value="" disabled>Select an integration...</option>
        {integrations.map((i) => (
          <option key={i.id} value={i.id}>{i.name}</option>
        ))}
      </select>

      {error && <p style={{ color: 'red' }}>{error}</p>}

      {q && (
        <div>
          <p>{q.text}{q.isRequired && ' *'}</p>

          {q.questionType === QuestionType.TextInput && (
            <input value={text} onChange={(e) => setText(e.target.value)} />
          )}

          {q.questionType !== QuestionType.TextInput && q.options.map((o) => {
            const single = q.questionType === QuestionType.SingleChoice
            return (
              <label key={o.id} style={{ display: 'block' }}>
                <input
                  type={single ? 'radio' : 'checkbox'}
                  name={q.id}
                  checked={picked.includes(o.id)}
                  onChange={(e) =>
                    setPicked(single ? [o.id] : e.target.checked
                      ? [...picked, o.id]
                      : picked.filter((id) => id !== o.id))
                  }
                />
                {o.label}
              </label>
            )
          })}

          <button onClick={submit}>Next</button>
        </div>
      )}

      {flow?.isComplete && (
        <div>
          <h3>Summary</h3>
          <ul>
            {summary.map((s, i) => (
              <li key={i}><b>{s.question}</b>: {s.value}</li>
            ))}
          </ul>
          {ordered
            ? <p>Order created.</p>
            : <button onClick={confirm}>Confirm</button>}
        </div>
      )}
    </div>
  )
}

export default App
