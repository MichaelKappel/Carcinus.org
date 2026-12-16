import { HttpAgent } from "@ag-ui/client";
import assert from "node:assert/strict";
const base = process.argv[2];
assert.match(base,/^http:\/\/127\.0\.0\.1:\d+$/);
const discovery = await fetch(base+"/agent-access/answers.json").then(r=>r.json());
assert.equal(discovery.agUi.endpoint, base+"/agent-access/answers/run");
for (const topic of discovery.topics) {
 const agent = new HttpAgent({url:discovery.agUi.endpoint, threadId:crypto.randomUUID(), initialState:{},
   initialMessages:[{id:crypto.randomUUID(),role:"user",content:topic.question}]});
 const order=[];
 await agent.runAgent({runId:crypto.randomUUID(),tools:[],context:[],forwardedProps:{}},
  {onEvent({event}) {order.push(event.type)}});
 const last=agent.messages.at(-1);
 assert.equal(last.role,"assistant");
 assert.equal(last.content,topic.answer+"\n\n"+topic.reference+" — "+topic.source);
 assert.deepEqual(order,["RUN_STARTED","TEXT_MESSAGE_START","TEXT_MESSAGE_CONTENT","TEXT_MESSAGE_CONTENT","TEXT_MESSAGE_END","RUN_FINISHED"]);
 console.log(topic.id,order.length,"events and matching answer");
}
