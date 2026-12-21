# SPDX-License-Identifier: MIT
"""Build a self-contained, per-user MSI with the Windows Installer API."""
from pathlib import Path
from ctypes import WinDLL, c_uint, c_void_p, byref
import os, subprocess, shutil, uuid
root=Path(__file__).resolve().parent
work=root/'work'
work.mkdir(exist_ok=True)
out=work/'Astra.msi'
out.parent.mkdir(exist_ok=True)
os.chdir(work)
api=WinDLL('msi')
def call(name,*args):
    rc=getattr(api,'Msi'+name)(*args)
    if rc: raise OSError(rc, name)
def guid():return '{'+str(uuid.uuid4()).upper()+'}'
db=c_uint()
call('OpenDatabaseW','stage.msi',c_void_p(3),byref(db))
def import_data(file,txt):
    Path(file).write_bytes(txt.replace('ی','ي').replace('ک','ك').replace('\n','\r\n').encode('cp1256'))
    try:call('DatabaseImportW',db,str(work),file)
    except:print('Error importing',file); raise
import_data('CP.idt','\n\n1256\t_ForceCodepage\n')
def table(name,cols,types,key,rows):
    txt='\n'.join(line.replace(' ','\t') for line in [cols,types,name+' '+key])+'\n'
    for row in rows:
        assert len(row)==len(cols.split()),(name,row)
        txt+='\t'.join(str(c) for c in row)+'\n'
    import_data(name+'.idt',txt)
def blob(table,key,filename):
    view=c_uint()
    col='Name'
    call('DatabaseOpenViewW',db,'INSERT INTO '+chr(96)+table+chr(96)+' ('+chr(96)+col+chr(96)+', '+chr(96)+'Data'+chr(96)+') VALUES (?, ?)',byref(view))
    rec=api.MsiCreateRecord(2)
    call('RecordSetStringW',rec,1,key)
    call('RecordSetStreamW',rec,2,str(filename))
    call('ViewExecute',view,rec)
    call('ViewClose',view)
    for h in (view,rec):call('CloseHandle',h)
props={
'ProductName':'Astra Wi-Fi Motion','Manufacturer':'Astra','ProductVersion':'1.2.0','ProductLanguage':'1033',
'ProductCode':'{A236C0C0-51AD-426E-8FC1-42E5A90C6ADA}','UpgradeCode':'{94436D09-0C24-4571-8558-D0E410B17D97}',
'SecureCustomProperties':'OLD_ASTRA','ARPPRODUCTICON':'Astra.ico','ARPNOMODIFY':'1','DefaultUIFont':'Normal','DISABLEADVTSHORTCUTS':'1'}
table('Property','Property Value','s72 l0','Property',props.items())
table('Directory','Directory Directory_Parent DefaultDir','s72 S72 l255','Directory',[
('TARGETDIR','','SourceDir'),('LocalAppDataFolder','TARGETDIR','.'),('APPS','LocalAppDataFolder','Programs'),
('INSTALLDIR','APPS','Astra'),('DesktopFolder','TARGETDIR','.'),('ProgramMenuFolder','TARGETDIR','.'),
('StartupFolder','TARGETDIR','.'),
('MENU','ProgramMenuFolder','Astra')])
table('Feature','Feature Feature_Parent Title Description Display Level Directory_ Attributes','s38 S38 L64 L255 I2 i2 S72 i2','Feature',[('Main','','Astra','',1,1,'INSTALLDIR',0)])
table('Component','Component ComponentId Directory_ Attributes Condition KeyPath','s72 S38 s72 i2 S255 S72','Component',[
('Application','{FA486886-6098-4B26-81D0-94339BFA22D8}','INSTALLDIR',0,'','Astra.exe')])
table('Registry','Registry Root Key Name Value Component_','s72 i2 l255 L255 L0 s72','Registry',[
('Installed',1,'Software\\AstraWifiMotion','Version','[ProductVersion]','Application')])
table('FeatureComponents','Feature_ Component_','s38 s72','Feature_ Component_', [('Main','Application')])
table('RemoveFile','FileKey Component_ FileName DirProperty InstallMode','s72 s72 L255 s72 i2','FileKey',[
('RemoveLogin','Application','ASTRAWFM.LNK|Astra Wi-Fi Motion.lnk','StartupFolder',2),
('RemoveMenu','Application','','MENU',2),('RemoveHome','Application','','INSTALLDIR',2)])
table('Upgrade','UpgradeCode VersionMin VersionMax Language Attributes Remove ActionProperty','s38 S20 S20 S255 i4 S255 s72','UpgradeCode VersionMin VersionMax Language Attributes',[(props['UpgradeCode'],'','1.2.0','',0,'','OLD_ASTRA')])
files=['Astra.exe','OFL.txt','Guide.txt','Uninstall.exe','LICENSE.txt']
shutil.copyfile(root/'LICENSE','LICENSE.txt')
shutil.copyfile(root/'OFL.txt','OFL.txt')
shutil.copyfile(root/'Guide.txt','Guide.txt')
table('File','File Component_ FileName FileSize Version Language Attributes Sequence','s72 s72 l255 i4 S72 S20 I2 i2','File',[
(f,'Application','UNINST.EXE|Uninstall.exe' if f=='Uninstall.exe' else f,Path(f).stat().st_size,'1.2.0.0' if i==1 else '','',512,i) for i,f in enumerate(files,1)])
Path('build.ddf').write_text('.OPTION EXPLICIT\n.Set CabinetNameTemplate=astra.cab\n.Set DiskDirectory1=.\n.Set CompressionType=MSZIP\n.Set Cabinet=on\n.Set Compress=on\n'+'\n'.join(files)+'\n')
subprocess.run(['makecab.exe','/F','build.ddf'],check=True)
table('Media','DiskId LastSequence DiskPrompt Cabinet VolumeLabel Source','i2 i4 L64 S255 S32 S72','DiskId',[(1,len(files),'','#astra.cab','','')])
blob('_Streams','astra.cab','astra.cab')
table('Icon','Name Data','s72 v0','Name',[])
blob('Icon','Astra.ico',root/'Astra.ico')
links=[]
for key,dest,name,args in [('Desktop','DesktopFolder','Astra',''),('Start','MENU','Astra',''),('Soft','MENU','SOFT|Astra - حالت سازگار','--software'),('Help','MENU','HELP|راهنما','')]:
    helpfile=key=='Help'
    links.append((key,dest,name,'Application','[#Guide.txt]' if helpfile else '[#Astra.exe]',args,'','','' if helpfile else 'Astra.ico','',1,'INSTALLDIR'))
table('Shortcut','Shortcut Directory_ Name Component_ Target Arguments Description Hotkey Icon_ IconIndex ShowCmd WkDir','s72 s72 l128 s72 s72 S255 L255 I2 S72 I2 I2 S72','Shortcut',links)
def sequence(name,seq):
    table(name,'Action Condition Sequence','s72 S255 I2','Action',[(r[0],r[2] if len(r)>2 else '',r[1]) for r in seq])
cost=[('FindRelatedProducts',25),('CostInitialize',800),('FileCost',900),('CostFinalize',1000)]
sequence('InstallExecuteSequence',cost+[
('InstallValidate',1400),('InstallInitialize',1500),('RemoveExistingProducts',1550,'OLD_ASTRA AND NOT Installed'),('ProcessComponents',1600),('UnpublishFeatures',1800),
('RemoveRegistryValues',2600),('RemoveShortcuts',3200),('RemoveFiles',3500),('RemoveFolders',3600),('CreateFolders',3700),
('InstallFiles',4000),('CreateShortcuts',4500),('WriteRegistryValues',5000),('RegisterUser',6000),('RegisterProduct',6100),
('PublishFeatures',6300),('PublishProduct',6400),('InstallFinalize',6600)])
table('TextStyle','TextStyle FaceName Size Color StyleBits','s72 l32 i2 I4 I2','TextStyle',[
('Normal','Segoe UI',10,'',0),('Heading','Segoe UI',17,0x533020,1),
('BodyText','Segoe UI',11,0x574638,0)])
dialogs=[];controls=[];events=[]
for page,heading,body,ok in [
('Welcome','نصب آسترا','برنامه برای حساب فعلی شما نصب می‌شود. میانبرهای آسترا روی دسکتاپ و در منوی شروع قرار می‌گیرند. برای پایش زنده به اتصال وای‌فای نیاز دارید.','نصب'),
('Done','نصب کامل شد','آسترا را از دسکتاپ یا منوی شروع باز کنید. اگر نمایش تصویر مشکل داشت از حالت سازگار در منوی شروع استفاده کنید.','پایان')]:
    end=page=='Done'
    dialogs.append((page,50,50,350,174,3,'Astra Wi-Fi Motion   1.2.0','OK','OK','OK' if end else 'Cancel'))
    controls.extend([(page,'Title','Text',19,14,312,32,99,'','{\\Heading}'+heading,'',''),
                     (page,'Body','Text',19,51,312,70,99,'','{\\BodyText}'+body,'',''),
                     (page,'OK','PushButton',249,133,82,25,3,'',ok,'OK' if end else 'Cancel','')])
    events.append((page,'OK','EndDialog','Return','1',1))
    if not end:
        controls.append((page,'Cancel','PushButton',157,133,82,25,3,'','انصراف','OK',''))
        events.append((page,'Cancel','EndDialog','Exit','1',1))
table('Dialog','Dialog HCentering VCentering Width Height Attributes Title Control_First Control_Default Control_Cancel','s72 i2 i2 i2 i2 I4 L128 s50 S50 S50','Dialog',dialogs)
table('Control','Dialog_ Control Type X Y Width Height Attributes Property Text Control_Next Help','s72 s50 s20 i2 i2 i2 i2 I4 S50 L0 S50 L50','Dialog_ Control',controls)
table('ControlEvent','Dialog_ Control_ Event Argument Condition Ordering','s72 s50 s50 l255 S255 I2','Dialog_ Control_ Event Argument Condition',events)
sequence('InstallUISequence',cost+[('Welcome',1200,'NOT Installed'),('ExecuteAction',1300),('Done',-1,'NOT Installed AND NOT REMOVE')])
si=c_uint()
call('GetSummaryInformationW',db,None,20,byref(si))
for k,v in {1:1256,2:'Installation Database',3:'Astra Wi-Fi Motion',4:'Astra',7:'Intel;1033',9:guid(),14:500,15:10,18:'Astra release builder'}.items():
    numeric=isinstance(v,int)
    call('SummaryInfoSetPropertyW',si,k,(2 if k==1 else 3) if numeric else 30,v if numeric else 0,None,None if numeric else v)
call('SummaryInfoPersist',si)
call('CloseHandle',si)
call('DatabaseCommit',db)
call('CloseHandle',db)
shutil.copyfile('stage.msi',out)
print(out)


