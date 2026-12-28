"""Optional per-user Windows Installer package. Use Python 3.10-3.12 on Windows.
Run after build.ps1: python tools/build_msi.py build/freeworker.exe
"""
import sys
from pathlib import Path
import msilib as m
from msilib import schema, sequence

exe = Path(sys.argv[1]).resolve(strict=True)
assert exe.name == "freeworker.exe"
version = "2.0.1"
output = exe.with_name("freeworker-" + version + "-setup.msi")
db = m.init_database(str(output),schema,"freeworker",
    "{E193FA66-B057-4052-9712-626988D8BA3E}",version,"freeworker")
summary = db.GetSummaryInformation(5)
summary.SetProperty(m.PID_TEMPLATE, "Intel;1033")
summary.SetProperty(m.PID_WORDCOUNT, 10)  # embedded cabinet, per-user
summary.SetProperty(m.PID_PAGECOUNT, 405)
summary.Persist()

def add(table,*records):
    m.add_data(db,table,list(records))

add("Property",("ARPNOMODIFY","1"),("LIMITUI","1"),("INSTALLLEVEL","1"),
    ("UpgradeCode","{679C3CBE-84A7-4B13-B3F2-78007930087B}"),
    ("ARPPRODUCTICON","freeworker.ico"),
    ("SecureCustomProperties","OLDWORKER;NEWWORKER"))
upgrade = "{679C3CBE-84A7-4B13-B3F2-78007930087B}"
add("Upgrade",(upgrade,None,version,None,1,None,"OLDWORKER"),
    (upgrade,version,None,None,2,None,"NEWWORKER"))
add("LaunchCondition",("Installed OR NOT NEWWORKER","A newer version of freeworker is already installed."))
add("RemoveFile",("MenuFolder","Core",None,"MENUDIR",2),
    ("LoginLink","Core","FWLOGI~1.LNK|freeworker-start-54b99466.lnk","FWSTART",2))
add("Directory",("TARGETDIR",None,"SourceDir"),
    ("LocalAppDataFolder","TARGETDIR","."),
    ("ProgramsDir","LocalAppDataFolder","Programs"),
    ("APPDIR","ProgramsDir","FREEWO~1|freeworker"),
    ("ProgramMenuFolder","TARGETDIR","."),
    ("MENUDIR","ProgramMenuFolder","FREEWO~1|freeworker"),
    ("StartupFolder","TARGETDIR","."),
    ("FWSTART","StartupFolder","."))
add("Feature",("Main",None,"freeworker",None,1,1,None,0))
add("Component",("Core","{FF9C0B84-94E2-4274-9CC4-AEB12497C792}","APPDIR",4,None,"UserInstall"))
add("Registry",("UserInstall",1,r"Software\freeworker\Installer","InstallPath","[APPDIR]","Core"))
add("FeatureComponents",("Main","Core"))
add("File",("FreeworkerExe","Core","FREEWO~1.EXE|freeworker.exe",exe.stat().st_size,version+".0",None,512,1))
add("Icon",("freeworker.ico",m.Binary(str(Path(__file__).resolve().parents[1]/"src"/"freeworker.ico"))))
add("Shortcut",("OpenFreeworker","MENUDIR","FREEWO~1|freeworker","Core","[#FreeworkerExe]",None,
                "freeworker",None,None,None,1,"APPDIR"))
for name in ("AdminUISequence","AdminExecuteSequence","InstallExecuteSequence","InstallUISequence"):
    add(name,*(r for r in getattr(sequence,name) if r[2]>0 and r[0] not in ("RemoveExistingProducts","LaunchConditions")))
for name in ("InstallExecuteSequence","InstallUISequence"):
    add(name,("LaunchConditions",None,250))
add("InstallExecuteSequence",("RemoveExistingProducts",None,1450))
cab = m.CAB("app.cab")
cab.append(str(exe),exe.name,"FreeworkerExe")
cab.commit(db)
db.Commit()
print(output)

