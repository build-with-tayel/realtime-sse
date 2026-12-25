const apiBaseUrl = process.env.EXPO_PUBLIC_API_URL;

if (!apiBaseUrl) {
  throw new Error(
    'EXPO_PUBLIC_API_URL is required. Copy .env.example to .env.local and set a URL your device can reach.',
  );
}

export const config = {
  apiBaseUrl: apiBaseUrl.replace(/\/+$/, ''),
} as const;
