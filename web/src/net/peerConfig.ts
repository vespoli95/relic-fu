import { util } from 'peerjs';

// Preserve PeerJS's direct and UDP relay routes. Also try TURN over TCP on
// networks where mobile browsers cannot send UDP to the relay.
export function peerConfig(): RTCConfiguration {
  return {
    iceServers: util.defaultConfig.iceServers.map(server => {
      const urls = [server.urls].flat();
      const tcp = urls.filter(url => url.startsWith('turn:') && !url.includes('?'))
        .map(url => url + '?transport=tcp');
      return { ...server, urls: [...urls, ...tcp] };
    }),
  };
}
