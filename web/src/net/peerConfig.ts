/// <reference types="vite/client" />
import { util } from 'peerjs';

// Optional public endpoint issuing short-lived ICE server credentials. Never
// put a provider API key or a TURN shared secret in the client bundle.
async function additionalServers(): Promise<RTCIceServer[]> {
  const endpoint = import.meta.env.VITE_ICE_SERVERS_URL;
  if (!endpoint) return [];
  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), 2000);
  try {
    const res = await fetch(endpoint, { cache: 'no-store', signal: controller.signal });
    if (!res.ok) return [];
    const servers = await res.json();
    if (!Array.isArray(servers)) return [];
    return servers.filter(server => {
      try {
        // Check individual entries so a bad provider response can't break direct play.
        new RTCPeerConnection({ iceServers: [server] }).close();
        return true;
      } catch {
        return false;
      }
    });
  } catch {
    return [];
  } finally {
    clearTimeout(timeout);
  }
}

export async function peerConfig(): Promise<RTCConfiguration> {
  const defaults = util.defaultConfig.iceServers.map(server => {
    const urls = [server.urls].flat();
    const tcp = urls.filter(url => url.startsWith('turn:') && !url.includes('?'))
      .map(url => url + '?transport=tcp');
    return { ...server, urls: [...urls, ...tcp] };
  });
  return { iceServers: [...defaults, ...await additionalServers()] };
}
