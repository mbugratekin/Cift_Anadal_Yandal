const {test}=require('node:test');
const assert=require('node:assert/strict');
const vm=require('node:vm');
const fs=require('node:fs');
const path=require('node:path');
const code=fs.readFileSync(path.join(__dirname,'../CapYandal.Web/wwwroot/js/gorusme.js'),'utf8');
function parse(input){return JSON.parse(JSON.stringify(vm.runInNewContext(code+';gorusmeMetniniCoz(input)',{input,document:{querySelectorAll:()=>[]}})));}

test('Tek metin mevcut blok oda ve çoklu gün sözleşmesini korur',()=>{
  assert.deepEqual(parse('A Blok · Oda 204\nSalı 14.00–16.30\nPerşembe 10:00-12:00'),{
    blok:'A Blok',oda:'204',araliklar:[{gun:2,baslangic:'14:00',bitis:'16:30'},{gun:4,baslangic:'10:00',bitis:'12:00'}]});
  assert.deepEqual(parse('A Blok Oda:204\nSALI 9-11'),{blok:'A Blok',oda:'204',araliklar:[{gun:2,baslangic:'09:00',bitis:'11:00'}]});
  assert.deepEqual(parse('Salı 14-16'),{blok:'',oda:'',araliklar:[{gun:2,baslangic:'14:00',bitis:'16:00'}]});
  assert.deepEqual(parse(''),{blok:'',oda:'',araliklar:[]});
});
test('Eksik ve geçersiz aralıklar kayda çevrilmez',()=>{
  for(const value of ['A Blok\nSalı','A Blok\nSalı 16-14','A Blok\nSalı 24-25','A Blok\nSalı 14:70-16:00','A Blok\nSalı 14-16\nSalı 14-16','A'.repeat(81)])
    assert.throws(()=>parse(value));
});
