export interface User {
    id: number;
    fullName: string;
    email: string;
    role: 'Employee' | 'Manager' | 'Hr';
    department: string;
    jobTitle: string
}

export interface LoginResponse {
    token: string;
    expiresAt: string;
    user: User
}

const TOKEN_KEY = 'hrms.token';

export const tokenStore = {
    get: () => sessionStorage.getItem(TOKEN_KEY),
    set: (t: string) => sessionStorage.setItem(TOKEN_KEY, t),
    clear: () => sessionStorage.removeItem(TOKEN_KEY)
};

export class ApiError extends Error {
  constructor(status: number, message: string) { super(message); }
}

let onUnauthorized: () => void = () => { };

export const setUnauthorizedHandler = (fn: () => void) => {
    onUnauthorized = fn;
};

export async function api<T = void>(path: string, { json, ...init }:
    Omit<RequestInit, 'body' | 'headers'> & {
        json?: unknown
    } = {}): Promise<T> {
    const token = tokenStore.get();
    const headers: Record<string, string> = {};
    if (json !== undefined)
        headers['Content-Type'] = 'application/json';
    if (token)
        headers.Authorization = `Bearer ${token}`;

    const res = await fetch('/api' + path, { ...init, headers, body: json !== undefined ? JSON.stringify(json) : undefined });
    const text = await res.text();
    let data: unknown;
    try {
        data = text ? JSON.parse(text) : undefined;
    } catch {
        data = undefined;
    }

    if (res.status == 401 && token) {
        tokenStore.clear();
        onUnauthorized();
    }
    if (!res.ok)
        throw new ApiError(res.status, (data as { error?: string } | undefined)?.error ??
            'Request failed (${res.status}).');
    return data as T;



}

