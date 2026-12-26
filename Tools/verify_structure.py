"""Static package checks only; this does not compile or run WPF or SQL."""
from pathlib import Path
import re
import xml.etree.ElementTree as ET
import zipfile
import json
root=Path(__file__).resolve().parents[1]
assert (root/'HucDoc.sln').is_file()
assert json.loads((root/'global.json').read_text())['sdk']['version']=='8.0.303'
for path in root.rglob('*'):
    if path.suffix.lower() in ('.xaml','.csproj'):
        ET.parse(path); print('XML OK:',path.relative_to(root))
proj=ET.parse(root/'HucDoc/HucDoc.csproj')
assert proj.find('.//TargetFramework').text=='net8.0-windows'
assert proj.find('.//UseWPF').text=='true'
ns={'w':'http://schemas.openxmlformats.org/wordprocessingml/2006/main'}
files=list((root/'Templates').glob('*.docx'))
assert len(files)==9
for p in files:
    with zipfile.ZipFile(p) as z:
        assert z.testzip() is None
        xml=ET.fromstring(z.read('word/document.xml'))
        text=''.join(t.text or '' for t in xml.findall('.//w:t',ns))
        if 'Unmarked' in p.name:
            assert '{{' not in text and 'Sample Student Name' in text
            print('DOCX unmarked test OK:',p.name);continue
        assert '{{' not in text
        tags=[x.get('{'+ns['w']+'}val','') for x in xml.findall('.//w:sdtPr/w:tag',ns)]
        assert tags and all(t.startswith('HucDoc:') for t in tags)
        assert 'HucDoc:DOCUMENT_NO' in tags or 'HucDoc:DocumentNo' in tags
        assert 'HucDoc:ISSUE_DATE' in tags or 'HucDoc:DocumentDate' in tags
        if 'Transcript' in p.name:
            assert 'HucDoc:COURSE_SCORE' in tags
            assert len(xml.findall('.//w:tr',ns))==2
        print('DOCX native field locations OK:',p.name,len(tags))
schema=(root/'Database/01_Create_HucDoc.sql').read_text(encoding='utf-8-sig')
for table in ['Students','Departments','Provinces','GradeScales','Courses','Signatories','Templates','TemplateFields','IssuedDocuments','AppUsers','AuditLog','Serials','Settings','SchemaInfo']:
    assert 'CREATE TABLE dbo.'+table+' (' in schema,table
assert 'DocumentNo nvarchar(80) NOT NULL UNIQUE' in schema
assert len(list((root/'HucDoc').rglob('*.cs')))>=20
migration=(root/'Database/04_Upgrade_v2.sql').read_text(encoding='utf-8-sig')
for t in ['ReferenceTables','ReferenceValues','DocumentTypes','GenderRules','Variables','TemplateVariables','TemplateSignatories','Roles','Permissions','RolePermissions','BackupHistory']:
    assert 'CREATE TABLE dbo.'+t+'(' in migration,t
assert 'RowVersion rowversion' in migration
assert 'INSERT dbo.SchemaInfo VALUES(2)' in migration
assert 'Microsoft.EntityFrameworkCore.SqlServer' in (root/'HucDoc/HucDoc.csproj').read_text()
assert (root/'HucDoc/Models/Entities.cs').exists() and (root/'HucDoc/ViewModels/ViewModels.cs').exists()
assert (root/'Tools/BackupWorker.ps1').exists() and (root/'Tools/InstallBackupTask.ps1').exists()
with zipfile.ZipFile(root/'Templates/Demo_Students_Import.xlsx') as z:
    assert z.testzip() is None
    ET.fromstring(z.read('xl/workbook.xml'))
    print('XLSX OK: Demo_Students_Import.xlsx')
v3=(root/'Database/06_Upgrade_v3.sql').read_text()
assert 'ADD BoundContent varbinary(max) NULL' in v3
assert 'VALUES(3)' in v3
assert "Property=\"WindowStartupLocation\"" not in (root/'HucDoc/App.xaml').read_text()
assert 'QUOTENAME(@constraint));' not in migration
assert 'sp_executesql @dropSql' in migration
assert 'BindSelection' not in (root/'HucDoc/Services/WordBinding.cs').read_text()
assert 'ContentControls.Add(0, range)' in (root/'HucDoc/Services/WordEditingSession.cs').read_text()
assert 'FillNative' in (root/'HucDoc/DocumentEngine.cs').read_text()
assert 'ReplaceParagraph' not in (root/'HucDoc/DocumentEngine.cs').read_text()
assert 'Save native Word bindings' in (root/'HucDoc/NativeWordWorkspace.cs').read_text()
assert 'BoundContent' in (root/'HucDoc/Services/IssueService.cs').read_text()
print('V3 migration, invalid setter repair, V4 native Word entry points OK.')
print('Schema declarations and project layout OK.')
print('WARNING: compilation, SQL execution, and Windows runtime are NOT verified here.')
v5=(root/'Database/07_Upgrade_v5.sql').read_text(encoding='utf-8-sig')
for table in ['Graduates','UniversityOrders','OrderStudents','StudentEvents','StudentFiles','FileRules','Subjects','TemplateHistory','ArchiveFiles','Auditors','GeneralFields']:
    assert 'CREATE TABLE dbo.'+table+'(' in v5,table
assert 'INSERT dbo.SchemaInfo VALUES(5)' in v5
assert 'student.Photo' in (root/'HucDoc/Services/IssueService.cs').read_text()
print('V5 migration structure and photo source OK')
for rel in ['HucDoc/Catalog.cs','HucDoc/Graduation.cs','HucDoc/Models/Entities.cs']:
    source=(root/rel).read_text()
    assert source.index('Stage2')<source.index('Stage3')<source.index('Stage4')
assert 'Stage3 nvarchar(100)' in v5 and "COL_LENGTH('dbo.Students','Stage3')" in v5
assert 'Catalogs.Students.Fields' in (root/'HucDoc/StudentImport.cs').read_text()
assert 'Catalogs.Students.Fields' in (root/'HucDoc/DocumentEngine.cs').read_text()
print('Stage3 field, migration and student field sources OK')
v6=(root/'Database/08_Upgrade_v6.sql').read_text()
assert 'VALUES(6)' in v6 and 'CREATE TABLE dbo.DocumentRequests(' in v6
assert 'CREATE TABLE dbo.RequestEvents(' in v6 and 'RequireReview bit' in v6
assert 'Revision rowversion' in v6
assert 'Issue.Review' in v6 and 'Issue.Approve' in v6
for f in ['GraduateEdit.cs','StudentProfile.cs','Requests.cs','WorkflowPolicy.cs','PhotoEditor.cs','ScanPdf.cs']:
    assert (root/'HucDoc'/f).exists()
assert 'SourceSearch' in (root/'HucDoc/NativeWordWorkspace.cs').read_text() or 'sourceSearch' in (root/'HucDoc/NativeWordWorkspace.cs').read_text()
print('V6 workflow schema, RTL source and module checks OK.')
