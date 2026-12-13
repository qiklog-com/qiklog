import { HttpTransportType, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import type { LinkTarget } from './link';
import type { Push } from './link-stream';

/** Live lines from the API's link hub. See src/QikLog.Api/Hubs/LinkHub.cs. */
export function createSignalRPush(target: LinkTarget): Push {
  const hub = new HubConnectionBuilder()
    .withUrl(`${target.api}/hubs/links`, {
      // The hub is WebSockets only, so there is nothing to negotiate.
      skipNegotiation: true,
      transport: HttpTransportType.WebSockets,
    })
    // Someone else's console is not ours to write to.
    .configureLogging(LogLevel.None)
    .build();

  return {
    async open(onLine, onClosed) {
      hub.on('LogReceived', onLine);
      hub.onclose(() => onClosed());
      await hub.start();
      const accepted = await hub.invoke<boolean>('SubscribeLink', target.id);
      if (!accepted) throw new Error('subscription refused');
    },
    close() {
      void hub.stop().catch(() => {});
    },
  };
}
