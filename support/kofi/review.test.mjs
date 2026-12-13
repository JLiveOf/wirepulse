// Offline only. No account, network or real event required.
import {DatabaseSync} from "node:sqlite";
import {readFileSync} from "node:fs";
import assert from "node:assert/strict";
import worker from "./worker.mjs";
const DB = new DatabaseSync(":memory:");
for (const file of ["schema.sql","optin.sql"]) DB.exec(readFileSync(new URL(file,import.meta.url),"utf8"));
const env = {KOFI_VERIFICATION_TOKEN:"fixture", DB:{prepare(sql){
  const stmt=DB.prepare(sql);
  return {all:()=>({results:stmt.all()}), bind:(...values)=>({run:()=>stmt.run(...values)})};
}}};
const send = data => worker.fetch(new Request("https://example.invalid/webhooks/kofi",{
  method:"POST", body:new URLSearchParams({data:JSON.stringify({type:"Donation",message_id:"demo",
  verification_token:"fixture",is_public:true,from_name:"do not retain",...data})})}),env);
const list=async()=> (await (await worker.fetch(new Request("https://example.invalid/supporters.json"),env)).json()).supporters;
assert.equal((await send({verification_token:"invalid"})).status,403);
await send({is_public:false});
assert.equal(DB.prepare("SELECT count(*) n FROM donations").get().n,0);
await send({});await send({});
assert.deepEqual(DB.prepare("SELECT alias FROM donations").all().map(row=>row.alias),[""]);
DB.exec("UPDATE donations SET approved=1");
assert.deepEqual(await list(),[]);
DB.exec("INSERT INTO credit_optins VALUES ('demo','Piano','proof',unixepoch(),unixepoch()+120)");
assert.deepEqual(await list(),["Piano"]);
DB.exec("UPDATE credit_optins SET granted=1,expires=2");
assert.deepEqual(await list(),[]);
DB.exec("DELETE FROM credit_optins");
assert.deepEqual(await list(),[]);
