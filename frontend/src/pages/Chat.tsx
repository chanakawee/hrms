import { useRef, useState, type FormEvent } from "react";
import { api } from '../api/client';
import { useAuth } from "../auth/AuthContext";

interface Msg {
    id: number;
    from: 'user' | 'bot' | 'error';
    text: string;
}

export default function Chat() {
    const { user, logout } = useAuth();
    const [messages, setMessage] = useState<Msg[]>([{ id: 0, from: 'bot', text: 'Hi, Try: who am i' }]);
    const [input, setInput] = useState('who am i');
    const [busy, setBusy] = useState(false);
    const nextId = useRef(1);


   
    const add = (from: Msg['from'], text: string) => {
        const id = nextId.current++;
        setMessage((list) => [...list, { id, from, text }]);
        return id;
    }

    const replace = (id: number, patch: Partial<Msg>) =>
        setMessage((list) => list.map((m) => (m.id === id ? { ...m, ...patch } : m)));

    async function ask(e: FormEvent) {
        e.preventDefault();
        const text = input.trim();
        if (!text || busy) return;

        setInput('');
        add('user', text);
        const replyId = add('bot', 'Thinking...');
        setBusy(true);
        try {
            const res = await api<{ answer: string }>('/chat', { method: 'POST', json: { message: text } });
            replace(replyId, { text: res.answer || '(No answer)' });
        } catch (err) {
            replace(replyId, { from: 'error', text: (err as Error).message });
        } finally {
            setBusy(false);
        }

    }
    return (
        <main className="chat-page">
            <header>
                <h1>HR assistant</h1>
                <span>{user?.fullName} · {user?.role}</span>
                <button onClick={logout}>Sign out</button>
            </header>

            <div className="log" aria-live="polite">
                {messages.map((m) => (
                    <div key={m.id} className={`bubble ${m.from}`}>{m.text}</div>   // plain text, never HTML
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
