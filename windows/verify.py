import pefile,pathlib
base=pathlib.Path('testq')
files={p.name.lower():p for p in base.iterdir()}
used=set()
def check(name):
    if name in used: return
    used.add(name)
    if name not in files: return
    pe=pefile.PE(str(files[name]),fast_load=True)
    pe.parse_data_directories(directories=[1])
    for imp in getattr(pe,'DIRECTORY_ENTRY_IMPORT',[]):check(imp.dll.decode().lower())
check('qemu-system-aarch64.exe')
print(sorted(used-files.keys()))
