import { useEffect, useRef, useState, type FormEvent } from "react";
import { api } from '../api/client';
import { useAuth } from "../auth/AuthContext";

interface Msg {
    id: number;
    from: 'user' | 'bot' | 'error';
    text: string;
    provider?: string,
    tools?: string[]
}
interface PendingApproval {
    id: string,
    action: string
}


const newSessionId = () => crypto.randomUUID ? crypto.randomUUID() :
    Date.now().toString(36) + '-' + Math.random().toString(36).slice(2);

const toolLabels: Record<string, string> = {
    check_leave_policy: 'policy agent',
    get_leave_balance: 'balance',
    calculate_leave_days: 'day count',
    get_holidays: 'holidays',
    get_my_leave_requests: 'my requests',
    submit_leave_request: 'submit request',
    cancel_leave_request: 'cancel request',
    list_team_pending_requests: 'team requests',
    approve_leave_request: 'approval',
}


export default function Chat() {
    const { user, logout } = useAuth();
    const [messages, setMessage] = useState<Msg[]>([{ id: 0, from: 'bot', text: 'Hi, Try: who am i' }]);
    const [input, setInput] = useState('who am i');
    const [busy, setBusy] = useState(false);
    const nextId = useRef(1);
    const sessionId = useRef(newSessionId());
    const [approvals, setApprovals] = useState<PendingApproval[]>([]);

    const add = (from: Msg['from'], text: string) => {
        const id = nextId.current++;
        setMessage((list) => [...list, { id, from, text }]);
        return id;
    }

    const replace = (id: number, patch: Partial<Msg>) =>
        setMessage((list) => list.map((m) => (m.id === id ? { ...m, ...patch } : m)));

    function newChat() {
        if (busy) return;
        sessionId.current = newSessionId();
        setMessage([{ id: nextId.current++, from: 'bot', text: 'New chat started. What would you like to know?' }]);
    }

    useEffect(() => {
        if (!busy) return;
        const timer = setInterval(() => {
            api<PendingApproval[]>('/approvals/pending').then(setApprovals).catch(() => { });
        }, 1000);
        return () => clearInterval(timer);
    }, [busy]);

    async function decide(id: string, approved: boolean) {
        try {
            await api('/approvals/' + id, { method: 'POST', json: { approved } });
            setApprovals((list) => list.filter((a) => a.id !== id));
        } catch (err) {
            add('error', (err as Error).message);
        }
    }


    async function ask(e: FormEvent) {
        e.preventDefault();
        const text = input.trim();
        if (!text || busy) return;

        setInput('');
        add('user', text);
        const replyId = add('bot', 'Thinking...');
        setBusy(true);

        const controller = new AbortController();
        const timer = setTimeout(() => controller.abort(), 90_000); // longer than the server default 60s
        try {
            const res = await api<{
                answer: string;
                provider: string,
                tools: string[]
            }>
                ('/chat', {
                    method: 'POST',
                    json: { sessionId: sessionId.current, message: text },
                    signal: controller.signal
                });
            replace(replyId, { text: res.answer || '(No answer)', provider: res.provider, tools: res.tools });
        } catch (err) {
            const aborted = (err as Error).name === 'AbortError';
            replace(replyId, {
                from: 'error', text: aborted ? 'The assistant took too long. Please try again.' :
                    (err as Error).message
            });
        } finally {
            clearTimeout(timer);
            setBusy(false);
            setApprovals([]);
        }

    }
    return (
        <main className="chat-page">
            <header>
                <h1>HR assistant</h1>
                <span>{user?.fullName} · {user?.role}</span>
                <button onClick={logout}>Sign out</button>

                <button onClick={newChat} disabled={busy}>New chat</button>
            </header>

            <div className="log" aria-live="polite">
                {messages.map((m) => (
                    <div key={m.id} className={`bubble ${m.from}`}>
                        {m.text}
                        {m.provider && (
                            <small className="source">
                                Answered by {m.provider}
                                {m.tools && m.tools.length > 0 ? ` · used ${m.tools.map((t) => toolLabels[t] ?? t).join(', ')}` : ''}
                            </small>
                        )}
                    </div>  // plain text, never HTML
                ))}
                {approvals.map((a) => (
                    <div key={a.id} className="approval">
                        <strong>The assistant wants to do this. Allow it?</strong>
                        <code>{a.action}</code>
                        <div>
                            <button onClick={() => decide(a.id, true)}>Approve</button>
                            <button onClick={() => decide(a.id, false)}>Reject</button>
                        </div>
                    </div>
                ))}
            </div>

            <form onSubmit={ask}>
                <input value={input} onChange={(e) => setInput(e.target.value)}
                    placeholder="Ask a question..." maxLength={2000} disabled={busy} />
                <button disabled={busy || !input.trim()}>Send</button>
            </form>
        </main>
    );
}
