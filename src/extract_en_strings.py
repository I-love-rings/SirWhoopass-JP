import UnityPy, sys, json
B=sys.argv[1]
env=UnityPy.load(B+"/localization-assets-shared_assets_all.bundle")
shared={}
for o in env.objects:
    if o.type.name=="MonoBehaviour":
        t=o.read_typetree()
        if t['m_Name']=="Strings Shared Data":
            for e in t['m_Entries']: shared[e['m_Id']]=e['m_Key']
            print("collection", t['m_TableCollectionName'], t['m_TableCollectionNameGuidString'], len(shared), file=sys.stderr)
def table(lang):
    import glob
    p=glob.glob(B+f"/localization-string-tables-*({lang})_assets_all.bundle")[0]
    env=UnityPy.load(p)
    for o in env.objects:
        if o.type.name=="MonoBehaviour":
            t=o.read_typetree()
            if 'm_TableData' in t:
                return {d['m_Id']:d['m_Localized'] for d in t['m_TableData']}, t
en,t=table('en')
print(json.dumps({k:v for k,v in t.items() if k not in('m_TableData',)},default=str)[:600],file=sys.stderr)
print(json.dumps(t['m_TableData'][0]),file=sys.stderr)
out=[{"id":i,"key":shared.get(i,""),"en":en[i]} for i in en]
json.dump(out,open("en_strings.json","w"),ensure_ascii=False,indent=1)
print(len(out), sum(len(x['en']) for x in out), file=sys.stderr)
