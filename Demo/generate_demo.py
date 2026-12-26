"""Rebuild the entirely synthetic HucDoc demonstration scripts and Word templates.
Requires python-docx, Pillow and reportlab only to regenerate; not needed on Windows to seed."""
from pathlib import Path
import io, random, re, json
from docx import Document
from docx.shared import Pt, Inches, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from PIL import Image,ImageDraw,ImageFont
from reportlab.pdfgen import canvas

ROOT=Path(__file__).resolve().parent
DB=ROOT.parent/'Database'
TEMPL=ROOT/'Templates'; ASSETS=ROOT/'Assets'
TEMPL.mkdir(exist_ok=True);ASSETS.mkdir(exist_ok=True)
def q(v):
    if v is None: return 'NULL'
    if isinstance(v,(int,float)):return str(v)
    return "N'"+str(v).replace("'","''")+"'"
def rows(seq):return ',\n'.join('('+','.join(q(v) for v in x)+')' for x in seq)
def hexdata(data):return '0x'+data.hex()
def read(f):return (DB/f).read_text(encoding='utf-8-sig')
# This script refuses to target any preexisting demo database and stops at the first SQL error.
setup=[":ON ERROR EXIT\nUSE master;\nGO\nIF DB_ID(N'HucDoc_Demo') IS NOT NULL THROW 51000,N'قاعدة HucDoc_Demo موجودة. لا تستبدلها؛ استخدمها أو اطلب من مدير SQL حذف نسخة اختبار فقط بعد النسخ الاحتياطي.',1;\nGO\n"]
for f in ('01_Create_HucDoc.sql','04_Upgrade_v2.sql','06_Upgrade_v3.sql','07_Upgrade_v5.sql','08_Upgrade_v6.sql','10_Upgrade_v6_1.sql','12_Upgrade_v6_3.sql'):
    s=read(f).replace("N'HucDoc'","N'HucDoc_Demo'").replace("[HucDoc]","[HucDoc_Demo]")
    s=re.sub(r'(?im)^USE HucDoc\s*;', 'USE [HucDoc_Demo];',s)
    setup.append(s+"\nGO\n")
setup.append("""USE [HucDoc_Demo];
GO
IF DB_NAME()<>N'HucDoc_Demo' OR (SELECT MAX(Version) FROM dbo.SchemaInfo)<>8 THROW 51000,N'قاعدة الاختبار غير جاهزة',1;
INSERT dbo.Settings(KeyName,ValueText) VALUES(N'DemoDatasetAllowed',N'1');
UPDATE dbo.Settings SET ValueText=N'جامعة افتراضية للتدريب فقط' WHERE KeyName=N'InstitutionAr';
UPDATE dbo.Settings SET ValueText=N'Demonstration University — TEST ONLY' WHERE KeyName=N'InstitutionEn';
UPDATE dbo.Settings SET ValueText=N'DEMO-' WHERE KeyName=N'NumberPrefix';
SELECT DB_NAME() DatabaseName,MAX(Version) DatabaseVersion FROM dbo.SchemaInfo;
GO
""")
(ROOT/'01_Create_HucDoc_Demo.sql').write_text('\n'.join(setup),encoding='utf-8-sig')

def mock(name,size,accent,kind):
    img=Image.new('RGB',size,'#F1F5F9');d=ImageDraw.Draw(img)
    d.rounded_rectangle((8,8,size[0]-9,size[1]-9),radius=12,outline=accent,width=3)
    try:font=ImageFont.truetype('DejaVuSans-Bold.ttf',max(13,size[0]//13))
    except:font=ImageFont.load_default()
    if kind=='photo':
        x=size[0]//2;y=size[1]//3
        d.ellipse((x-30,y-30,x+30,y+30),fill='#94A3B8')
        d.rounded_rectangle((x-49,y+36,x+49,y+102),radius=28,fill='#94A3B8')
    text="DEMO PHOTO" if kind=='photo' else name
    bbox=d.textbbox((0,0),text,font=font);d.text(((size[0]-(bbox[2]-bbox[0]))//2,size[1]-37 if kind=='photo' else (size[1]-(bbox[3]-bbox[1]))//2-4),text,font=font,fill=accent)
    b=io.BytesIO();img.save(b,format='PNG',optimize=True);data=b.getvalue();(ASSETS/(kind+'.png')).write_bytes(data);return data
photo=mock('DEMO PHOTO',(220,265),'#475569','photo')

logo=mock('DEMO',(220,220),'#D91F3C','logo')
buf=io.BytesIO();c=canvas.Canvas(buf,pagesize=(595,842));c.setFont('Helvetica-Bold',24);c.setFillColorRGB(.72,.1,.17);c.drawString(65,740,'DEMO ATTACHMENT - NOT VALID');c.setFillColorRGB(.1,.1,.1);c.setFont('Helvetica',13);c.drawString(65,700,'Synthetic test file for HucDoc.');c.drawString(65,680,'No real identity, school record or official signature.');c.showPage();c.save();pdf=buf.getvalue();(ASSETS/'DEMO_Attachment.pdf').write_bytes(pdf)
# Linked native content controls. No visible marker syntax.
def rtl(p):
    p.alignment=WD_ALIGN_PARAGRAPH.RIGHT
    pp=p._p.get_or_add_pPr();bd=OxmlElement('w:bidi');bd.set(qn('w:val'),'1');pp.insert_element_before(bd,'w:adjustRightInd','w:snapToGrid','w:spacing','w:ind','w:contextualSpacing','w:mirrorIndents','w:suppressOverlap','w:jc','w:textDirection','w:textAlignment','w:textboxTightWrap','w:outlineLvl','w:divId','w:cnfStyle','w:rPr','w:sectPr','w:pPrChange')
def control(p,token,label,sample,ar):
    s=OxmlElement('w:sdt');prop=OxmlElement('w:sdtPr')
    for typ,val in [('alias',label),('tag','HucDoc:'+token)]:
        e=OxmlElement('w:'+typ);e.set(qn('w:val'),val);prop.append(e)
    s.append(prop);content=OxmlElement('w:sdtContent');run=OxmlElement('w:r');rp=OxmlElement('w:rPr')
    if ar: e=OxmlElement('w:rtl');rp.append(e)
    run.append(rp);t=OxmlElement('w:t');t.text=sample;run.append(t);content.append(run);s.append(content);p._p.append(s)
def plain_copy(doc):
    import zipfile
    from lxml import etree
    b=io.BytesIO();doc.save(b);b.seek(0);out=io.BytesIO()
    with zipfile.ZipFile(b) as zin,zipfile.ZipFile(out,'w',zipfile.ZIP_DEFLATED) as zout:
        for item in zin.infolist():
            data=zin.read(item.filename)
            if item.filename=='word/document.xml':
                tree=etree.fromstring(data);ns={'w':'http://schemas.openxmlformats.org/wordprocessingml/2006/main'}
                for s in tree.xpath('//w:sdt',namespaces=ns):
                    parent=s.getparent();index=parent.index(s)
                    for child in list(s.find('{'+ns['w']+'}sdtContent')):
                        parent.insert(index,child);index+=1
                    parent.remove(s)
                data=etree.tostring(tree,encoding='UTF-8',xml_declaration=True,standalone=True)
            zout.writestr(item,data)
    return out.getvalue()
templates=[]
def make_template(code,lang,kind):
    ar=lang=='ar';doc=Document();sec=doc.sections[0]
    sec.top_margin=Inches(.75);sec.bottom_margin=Inches(.7)
    style=doc.styles['Normal'];style.font.name='Arial';style.font.size=Pt(11)
    p=doc.add_paragraph();p.alignment=WD_ALIGN_PARAGRAPH.CENTER
    rr=p.add_run('نموذج تجريبي — غير صالح للاستخدام الرسمي' if ar else 'DEMONSTRATION — NOT AN OFFICIAL DOCUMENT');rr.bold=True;rr.font.color.rgb=RGBColor.from_string('B91C1C');rr.font.size=Pt(13)
    titles={'certificate':('تأييد تخرج','Graduation confirmation'),'rank':('وثيقة تخرج بالمعدل والتسلسل','Graduate certificate with rank'),'study':('تأييد استمرار بالدراسة','Enrolment confirmation'),'transcript':('كشف درجات تجريبي','Demonstration transcript')}
    p=doc.add_paragraph();p.alignment=WD_ALIGN_PARAGRAPH.CENTER;p.add_run(titles[kind][0 if ar else 1]).bold=True
    defs=[]
    def f(token,lab,src,sample,typ='text',req=1,opts=''):
        p=doc.add_paragraph();
        if ar:rtl(p)
        p.add_run(lab+' : ');control(p,token,lab,sample,ar)
        defs.append((token,lab,typ,lang,src,req,opts,len(defs)))
    suf='Ar' if ar else 'En'
    f('StudentName','الاسم' if ar else 'Name','student.Name'+suf,'اسم تجريبي' if ar else 'Sample name')
    f('Department','القسم' if ar else 'Department','student.Department'+suf,'قسم تجريبي' if ar else 'Sample department')
    f('DocumentNo','العدد' if ar else 'Number','system.DocumentNo','DEMO-000001')
    f('IssueDate','التاريخ' if ar else 'Date','system.IssueDate','2026-12-26','date')
    f('StudyType','الدراسة' if ar else 'Study type','student.StudyType'+suf,'صباحي' if ar else 'Morning')
    if kind=='study':
        f('Stage','المرحلة' if ar else 'Stage','student.Stage','2')
        f('AdmissionYear','سنة القبول' if ar else 'Admission year','student.AdmissionYear','2024-2025')
    else:
        f('GraduationYear','سنة التخرج' if ar else 'Graduation year','student.GraduationYear','2025-2026')
        f('OrderNo','الأمر الجامعي' if ar else 'University order','student.OrderNo','DEMO-GRAD',req=0)
        f('OrderDate','تاريخ الأمر' if ar else 'Order date','student.OrderDate','2026-07-15','date',req=0)
        if kind=='rank':
            for token,lab,src in [('GPA','المعدل' if ar else 'GPA','student.GPA'),('Rank','التسلسل' if ar else 'Rank','student.RankNo'),('FirstGPA','معدل الأول' if ar else 'First GPA','student.FirstGPA'),('Count','عدد الخريجين' if ar else 'Cohort size','student.GraduateCount')]:
                f(token,lab,src,'85','number')
            f('Photo','الصورة' if ar else 'Photo','student.Photo','صورة تجريبية' if ar else 'Demo photo','image',0,'30x38')
    if kind=='transcript':
        cols=[('COURSE_STAGE','المرحلة' if ar else 'Stage'),('COURSE_SEMESTER','الفصل' if ar else 'Term'),('COURSE_NAME_AR' if ar else 'COURSE_NAME_EN','المادة' if ar else 'Subject'),('COURSE_CREDITS','الوحدات' if ar else 'Credits'),('COURSE_SCORE','الدرجة' if ar else 'Score'),('COURSE_GRADE_AR' if ar else 'COURSE_GRADE_EN','التقدير' if ar else 'Grade')]
        table=doc.add_table(rows=2,cols=len(cols));table.style='Table Grid'
        look=table._tbl.tblPr.find(qn('w:tblLook'))
        if look is not None:table._tbl.tblPr.remove(look)
        for i,(key,label) in enumerate(cols):
            table.rows[0].cells[i].text=label
            p=table.rows[1].cells[i].paragraphs[0]
            if ar:rtl(p)
            control(p,key,label,'—',ar)
    f('Responsible','مسؤول' if ar else 'Responsible officer','signer.NameAndTitle'+suf,'اسم المسؤول والمنصب' if ar else 'Officer name and title')
    # Separate signer 2 fields to test synchronization, and blank manual signature space.
    f('ReviewerName','اسم المسؤول الثاني' if ar else 'Second officer name','signer2.Name'+suf,'اسم ثانٍ' if ar else 'Second name')
    f('ReviewerTitle','منصب المسؤول الثاني' if ar else 'Second officer title','signer2.Title'+suf,'منصب ثانٍ' if ar else 'Second role')
    f('Signature','مكان التوقيع اليدوي' if ar else 'Handwritten signature','signature.manual','          ','text',0)
    src=io.BytesIO();doc.save(src);bound=src.getvalue();original=plain_copy(doc)
    name=('تجريبي • '+titles[kind][0]+' • عربي') if ar else 'DEMO • '+titles[kind][1]+' • English'
    fname='DEMO_'+kind+'_'+lang+'.docx';(TEMPL/fname).write_bytes(bound)
    templates.append((name,code,lang,fname,original,bound,defs))
for lang in ('ar','en'):
    for code,kind in [('Graduation','certificate'),('GraduationRank','rank'),('StudyProof','study'),('Transcript','transcript')]:
        make_template(code,lang,kind)

departments=[
('D01','هندسة الحاسوب','Computer Engineering','هندسة','Engineering','بكالوريوس هندسة','Bachelor of Engineering'),
('D02','الهندسة المدنية','Civil Engineering','هندسة','Engineering','بكالوريوس هندسة','Bachelor of Engineering'),
('D03','المحاسبة','Accounting','إدارة واقتصاد','Administration and Economics','بكالوريوس محاسبة','Bachelor of Accounting'),
('D04','تقنيات المختبرات الطبية','Medical Laboratory Technology','تقنيات صحية','Health Technologies','بكالوريوس تقنيات طبية','Bachelor of Medical Technology'),
('D05','القانون','Law','قانون','Law','بكالوريوس قانون','Bachelor of Law')]
specials=[
[('برمجة','Programming'),('دوائر رقمية','Digital Circuits'),('شبكات الحاسوب','Computer Networks'),('أنظمة تشغيل','Operating Systems')],
[('رسم هندسي','Engineering Drawing'),('ميكانيك الموائع','Fluid Mechanics'),('تحليل إنشائي','Structural Analysis'),('هندسة الطرق','Transportation Engineering')],
[('مبادئ المحاسبة','Accounting Principles'),('محاسبة التكاليف','Cost Accounting'),('التدقيق','Auditing'),('المالية العامة','Public Finance')],
[('الكيمياء السريرية','Clinical Chemistry'),('أحياء مجهرية','Microbiology'),('علم الدم','Hematology'),('المناعة','Immunology')],
[('القانون المدني','Civil Law'),('القانون الدستوري','Constitutional Law'),('القانون الجزائي','Criminal Law'),('القانون التجاري','Commercial Law')]]
subjects=[]
for index,(code,*_) in enumerate(departments):
    for stage in range(1,5):
        for semester in range(1,3):
            for pos,(ar,en) in enumerate(specials[index],1):
                suffix=(stage-1)*2+semester
                subjects.append((code,str(stage),str(semester),f'{code}-{stage}{semester}{pos}',f'{ar} {suffix}',f'{en} {suffix}',2+((pos+stage)%3),(stage-1)*8+(semester-1)*4+pos))
male=[('أحمد','Ahmed'),('محمد','Mohammed'),('علي','Ali'),('حسن','Hassan'),('حسين','Hussein'),('مصطفى','Mustafa'),('عباس','Abbas'),('كرار','Karrar'),('سجاد','Sajjad'),('عمر','Omar'),('يوسف','Yusuf'),('مهدي','Mahdi'),('زيد','Zaid'),('أمير','Ameer'),('حيدر','Haider'),('سيف','Saif'),('فاضل','Fadhil'),('باسم','Basim'),('مؤمل','Muammal'),('مرتضى','Murtadha')]
female=[('فاطمة','Fatima'),('زينب','Zainab'),('مريم','Maryam'),('آية','Aya'),('نور','Noor'),('هدى','Huda'),('سارة','Sara'),('رنا','Rana'),('رقية','Ruqayya'),('حوراء','Hawraa'),('بتول','Batool'),('شهد','Shahad'),('زهراء','Zahraa'),('آلاء','Alaa'),('رغد','Raghad'),('ريم','Reem'),('دعاء','Duaa'),('نسيم','Naseem'),('إسراء','Israa'),('أمل','Amal')]
fathers=[('كريم','Karim'),('عبدالله','Abdullah'),('صادق','Sadiq'),('سالم','Salim'),('نزار','Nizar'),('جواد','Jawad'),('رياض','Riyadh'),('قاسم','Qasim'),('عادل','Adil'),('نبيل','Nabil'),('جمال','Jamal'),('حامد','Hamid'),('بشير','Bashir'),('محمود','Mahmoud'),('سعد','Saad'),('ماجد','Majid'),('ثامر','Thamer'),('ناظم','Nazim'),('حازم','Hazim'),('يعقوب','Yaqoub')]
families=[('التميمي','Al-Tamimi'),('الهاشمي','Al-Hashimi'),('العبيدي','Al-Obaidi'),('الموسوي','Al-Musawi'),('الجبوري','Al-Jubouri'),('الشمري','Al-Shammari'),('الكعبي','Al-Kaabi'),('الربيعي','Al-Rubaie'),('الخزاعي','Al-Khuzai'),('النعيمي','Al-Nuaimi')]
provs=['Baghdad','Basra','Karbala','Najaf','Babylon','Wasit','Dhi Qar','Maysan','Muthanna','Al-Qadisiyah','Diyala','Al-Anbar','Saladin','Nineveh','Kirkuk','Erbil','Duhok','Sulaymaniyah','Halabja']
rng=random.Random(62510)
people=[]
names=set()
for n in range(1,1001):
    gender='Female' if rng.randrange(2) else 'Male'
    while True:
        parts=[rng.choice(female if gender=='Female' else male),rng.choice(fathers),rng.choice(fathers),rng.choice(families)]
        ar=' '.join(p[0] for p in parts);en=' '.join(p[1] for p in parts)
        if ar not in names:names.add(ar);break
    dep=rng.choice(departments)[0];study=rng.choice(['Morning','Morning','Evening']);grad=n>600
    stage=4 if grad else rng.randint(1,4)
    year=rng.choice([2024,2025,2026]) if grad else 0
    admission=year-4 if grad else 2026-stage+1
    state='Graduate' if grad else rng.choices(['Current','Deferred','Failed','Transferred','Closed','Ready'],[78,5,7,3,2,5])[0]
    if state=='Ready':stage=4;admission=2023
    people.append((n,ar,en,gender,dep,study,stage,year,admission,rng.choice(provs),state,'First' if rng.randrange(5) else 'Second',rng.choice(['General','General','General','Private','Martyrs']),rng.choice(['Scientific','Literary']),round(rng.uniform(60,98),2),rng.randint(0,2) if state=='Failed' else 0))
# Dataset guard and seed: no destructive SQL, all-or-nothing insertion.
s=[]
s.append("""-- HucDoc DEMO ONLY. Create a local admin in HucDoc_Demo before running.
USE [HucDoc_Demo];
GO
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRAN;
 IF DB_NAME()<>N'HucDoc_Demo' THROW 51000,N'لا يسمح بتشغيل البيانات الوهمية خارج قاعدة HucDoc_Demo',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Settings WITH(UPDLOCK,HOLDLOCK) WHERE KeyName=N'DemoDatasetAllowed' AND ValueText=N'1') THROW 51000,N'قاعدة ليست مخصصة للبيانات التجريبية',1;
 IF (SELECT MAX(Version) FROM dbo.SchemaInfo)<>8 THROW 51000,N'المخطط المطلوب 8',1;
 IF EXISTS(SELECT 1 FROM dbo.Students) OR EXISTS(SELECT 1 FROM dbo.Templates) OR EXISTS(SELECT 1 FROM dbo.Signatories) OR EXISTS(SELECT 1 FROM dbo.Departments) THROW 51000,N'يوجد محتوى بالفعل؛ لا تخلط البيانات ولا تعِد الاستيراد',1;
 DECLARE @u int=(SELECT TOP(1) u.Id FROM dbo.AppUsers u JOIN dbo.Roles r ON r.Id=u.RoleId WHERE r.Code=N'Admin' AND u.Active=1 ORDER BY u.Id);
 IF @u IS NULL THROW 51000,N'افتح HucDoc_Demo وأنشئ مديراً أولاً ثم أعد تشغيل هذا الملف',1;
""")
s.append("DECLARE @photo varbinary(max)="+hexdata(photo)+", @pdf varbinary(max)="+hexdata(pdf)+";\n")
import base64
s.append("INSERT dbo.Settings(KeyName,ValueText) VALUES(N'AppLogoBase64',"+q(base64.b64encode(logo).decode())+");\n")
s.append("""INSERT dbo.ReferenceValues(TableId,Code,NameAr,NameEn,SortOrder)
 SELECT t.Id,x.Code,x.Ar,x.En,x.Ord FROM dbo.ReferenceTables t CROSS JOIN(VALUES
 (N'Private',N'النفقة الخاصة',N'Private admission',2),(N'Martyrs',N'ذوي الشهداء',N'Martyrs families',3))x(Code,Ar,En,Ord)
 WHERE t.Code=N'AdmissionChannels' AND NOT EXISTS(SELECT 1 FROM dbo.ReferenceValues v WHERE v.TableId=t.Id AND v.Code=x.Code);
 INSERT dbo.ReferenceValues(TableId,Code,NameAr,NameEn,SortOrder)
 SELECT t.Id,x.Code,x.Ar,x.En,x.Ord FROM dbo.ReferenceTables t CROSS JOIN(VALUES
 (N'AssistantDean',N'معاون العميد',N'Assistant Dean',4),(N'DocumentOfficer',N'مسؤول الوثائق',N'Documents Officer',5),(N'SeniorAuditor',N'مدقق أول',N'Senior Auditor',6))x(Code,Ar,En,Ord)
 WHERE t.Code=N'Positions' AND NOT EXISTS(SELECT 1 FROM dbo.ReferenceValues v WHERE v.TableId=t.Id AND v.Code=x.Code);
 DECLARE @ref table(Tbl nvarchar(80),Code nvarchar(80),Id int, Ar nvarchar(200), En nvarchar(200),PRIMARY KEY(Tbl,Code));
 INSERT @ref SELECT t.Code,v.Code,v.Id,v.NameAr,v.NameEn FROM dbo.ReferenceValues v JOIN dbo.ReferenceTables t ON t.Id=v.TableId;
 INSERT dbo.Departments(Code,NameAr,NameEn,CollegeAr,CollegeEn,DegreeAr,DegreeEn,SpecialtyAr,SpecialtyEn,StudySystem,Stages,Terms,StudyOptions,Requirements,TrainingRules,WeightRules)
 SELECT x.Code,x.Ar,x.En,x.CAr,x.CEn,x.DAr,x.DEn,x.Ar,x.En,N'نظام فصلي تجريبي',4,8,N'صباحي ومسائي',N'خطة وهمية للاختبار وليست شروط الجامعة',N'تدريبان تجريبيان',N'25,25,25,25'
 FROM(VALUES
"""+rows(departments)+""")x(Code,Ar,En,CAr,CEn,DAr,DEn);
 INSERT dbo.Subjects(DepartmentId,Stage,Semester,CourseCode,NameAr,NameEn,Credits,SortOrder)
 SELECT d.Id,x.Stage,x.Semester,x.CourseCode,x.Ar,x.En,x.Credits,x.Ord FROM(VALUES
"""+rows(subjects)+""")x(Dept,Stage,Semester,CourseCode,Ar,En,Credits,Ord) JOIN dbo.Departments d ON d.Code=x.Dept;
 DECLARE @people table(N int PRIMARY KEY,NameAr nvarchar(220),NameEn nvarchar(220),Gender nvarchar(12),Dept nvarchar(30),Study nvarchar(80),Stage int,GradYear int,AdmitYear int,Province nvarchar(150),State nvarchar(80),Exam nvarchar(80),Channel nvarchar(80),Branch nvarchar(80),SchoolAverage decimal(6,2),Failed int);
 INSERT @people VALUES
"""+rows(people)+""";
 INSERT dbo.Students(StudentNo,NameAr,NameEn,Gender,DepartmentId,ProvinceId,Stage,StudyTypeId,StudyTypeAr,StudyTypeEn,AdmissionChannelId,AdmissionChannelAr,AdmissionChannelEn,SchoolBranchId,SchoolBranchAr,SchoolBranchEn,SchoolAverage,SchoolGraduationYear,AdmissionYear,FailedYears,SchoolCertificate,CertificateVerification,MedicalExam,Training,Training2,Stage1,Stage2,Stage3,Stage4,Stage5,StatusId,Notes,Notes2,BirthDate,ExamRoundId,GraduationYear)
 SELECT CONCAT(N'DEMO-',RIGHT('0000'+CONVERT(varchar(4),p.N),4)),p.NameAr,p.NameEn,p.Gender,d.Id,pr.Id,CONVERT(nvarchar(10),p.Stage),st.Id,st.Ar,st.En,ac.Id,ac.Ar,ac.En,sb.Id,sb.Ar,sb.En,p.SchoolAverage,CONCAT(p.AdmitYear-1,N'-',p.AdmitYear),CONCAT(p.AdmitYear,N'-',p.AdmitYear+1),p.Failed,
 CASE WHEN p.N%9=0 AND p.GradYear=0 THEN N'ناقصة' ELSE N'مستلمة' END,
 CASE WHEN p.N%7=0 AND p.GradYear=0 THEN N'بانتظار الرد' ELSE N'مؤيدة تجريبياً' END,
 CASE WHEN p.N%11=0 AND p.GradYear=0 THEN N'ناقص' ELSE N'مكتمل تجريبياً' END,
 CASE WHEN p.Stage>=3 THEN N'مكتمل تجريبياً' ELSE N'لم يحن الموعد' END,
 CASE WHEN p.GradYear>0 OR p.State=N'Ready' THEN N'مكتمل تجريبياً' ELSE N'غير مكتمل' END,
 CASE WHEN p.Stage>1 OR p.GradYear>0 THEN N'ناجح' ELSE N'قيد الدراسة' END,
 CASE WHEN p.Stage>2 OR p.GradYear>0 THEN N'ناجح' WHEN p.Stage=2 THEN N'قيد الدراسة' END,
 CASE WHEN p.Stage>3 OR p.GradYear>0 THEN N'ناجح' WHEN p.Stage=3 THEN N'قيد الدراسة' END,
 CASE WHEN p.GradYear>0 OR p.State=N'Ready' THEN N'ناجح' WHEN p.Stage=4 THEN N'قيد الدراسة' END,NULL,ss.Id,
 N'سجل وهمي للتدريب فقط',CASE WHEN p.N%7=0 THEN N'حالة لاختبار الاستكمال' ELSE N'بيانات اختبار' END,DATEFROMPARTS(p.AdmitYear-18,1+p.N%12,1+p.N%28),er.Id,
 CASE WHEN p.GradYear>0 THEN CONCAT(p.GradYear-1,N'-',p.GradYear) END
 FROM @people p JOIN dbo.Departments d ON d.Code=p.Dept JOIN dbo.Provinces pr ON pr.NameEn=p.Province
 JOIN @ref st ON st.Tbl=N'StudyTypes' AND st.Code=p.Study JOIN @ref ac ON ac.Tbl=N'AdmissionChannels' AND ac.Code=p.Channel
 JOIN @ref sb ON sb.Tbl=N'SchoolBranches' AND sb.Code=p.Branch JOIN @ref ss ON ss.Tbl=N'StudentStates' AND ss.Code=p.State
 JOIN @ref er ON er.Tbl=N'ExamRounds' AND er.Code=p.Exam;
 DECLARE @map table(N int PRIMARY KEY,StudentId int UNIQUE);
 INSERT @map SELECT p.N,s.Id FROM @people p JOIN dbo.Students s ON s.StudentNo=CONCAT(N'DEMO-',RIGHT('0000'+CONVERT(varchar(4),p.N),4));
 IF (SELECT COUNT(*) FROM @map)<>1000 THROW 51000,N'عدد السجلات لا يطابق بيانات الاختبار',1;
 -- Scores vary deterministically; graduates always pass and current records include missing/failing scores.
 INSERT dbo.Courses(StudentId,AcademicYear,Stage,Semester,CourseCode,NameAr,NameEn,Credits,Score,GradeAr,GradeEn,SortOrder,RoundName,CourseStatus,Remarks)
 SELECT m.StudentId,CONCAT(p.AdmitYear+CONVERT(int,su.Stage)-1,N'-',p.AdmitYear+CONVERT(int,su.Stage)),su.Stage,su.Semester,su.CourseCode,su.NameAr,su.NameEn,su.Credits,sc.Score,gr.NameAr,gr.NameEn,su.SortOrder,er.Ar,
 CASE WHEN sc.Score IS NULL THEN N'بانتظار الدرجة' WHEN sc.Score<50 THEN N'راسب' ELSE N'ناجح' END,
 CASE WHEN sc.Score IS NULL THEN N'نقص تجريبي' WHEN p.N%13=0 THEN N'مراجعة تجريبية' END
 FROM @map m JOIN @people p ON p.N=m.N JOIN dbo.Students st ON st.Id=m.StudentId
 JOIN dbo.Subjects su ON su.DepartmentId=st.DepartmentId AND CONVERT(int,su.Stage)<=p.Stage
 JOIN @ref er ON er.Tbl=N'ExamRounds' AND er.Code=p.Exam
 CROSS APPLY(SELECT CONVERT(decimal(6,2),CASE WHEN p.GradYear=0 AND CONVERT(int,su.Stage)=p.Stage AND p.N%7=0 AND su.Semester=N'2' THEN NULL
 WHEN p.GradYear=0 AND p.State=N'Failed' AND su.SortOrder%5=0 THEN 42+(p.N%7)
 ELSE 52+(p.N*17+su.SortOrder*11+(p.N%19)*su.SortOrder)%47 END) Score)sc
 OUTER APPLY(SELECT TOP(1) NameAr,NameEn FROM dbo.GradeScales WHERE sc.Score BETWEEN MinScore AND MaxScore ORDER BY MinScore DESC)gr;
 -- Current students have averages derived from available course grades.
 ;WITH CurrentAvg AS(
 SELECT c.StudentId,CAST(SUM(c.Score*c.Credits)/NULLIF(SUM(CASE WHEN c.Score IS NOT NULL THEN c.Credits ELSE 0 END),0) AS decimal(6,2)) GPA
 FROM dbo.Courses c GROUP BY c.StudentId
 )
 UPDATE st SET GPA=a.GPA,GradeScaleId=gs.Id
 FROM dbo.Students st JOIN CurrentAvg a ON a.StudentId=st.Id OUTER APPLY(SELECT TOP(1) Id FROM dbo.GradeScales WHERE a.GPA BETWEEN MinScore AND MaxScore ORDER BY MinScore DESC)gs;
 -- Admission and graduation orders, with some intentionally unassigned graduation orders.
 INSERT dbo.UniversityOrders(TypeId,OrderNo,OrderDate,Subject,Scan,Ext)
 SELECT (SELECT Id FROM @ref WHERE Tbl=N'OrderTypes' AND Code=N'Admission'),CONCAT(N'DEMO-ADM-',a.AdmitYear),DATEFROMPARTS(a.AdmitYear,9,1),N'أمر قبول تجريبي فقط',@pdf,'pdf'
 FROM(SELECT DISTINCT AdmitYear FROM @people)a;
 INSERT dbo.UniversityOrders(TypeId,OrderNo,OrderDate,Subject,Scan,Ext)
 SELECT (SELECT Id FROM @ref WHERE Tbl=N'OrderTypes' AND Code=N'Graduation'),CONCAT(N'DEMO-GRAD-',a.GradYear,N'-',a.Dept,N'-',a.Study),DATEFROMPARTS(a.GradYear,7,15),N'أمر تخرج وهمي للاختبار',@pdf,'pdf'
 FROM(SELECT DISTINCT GradYear,Dept,Study FROM @people WHERE GradYear>0)a;
 INSERT dbo.OrderStudents(OrderId,StudentId)
 SELECT o.Id,m.StudentId FROM @people p JOIN @map m ON m.N=p.N JOIN dbo.UniversityOrders o ON o.OrderNo=CONCAT(N'DEMO-ADM-',p.AdmitYear);
 ;WITH AvgGrade AS (
 SELECT m.StudentId,p.N,p.Dept,p.Study,p.GradYear,CAST(SUM(c.Score*c.Credits)/NULLIF(SUM(c.Credits),0) AS decimal(10,6)) GPA
 FROM @map m JOIN @people p ON p.N=m.N JOIN dbo.Courses c ON c.StudentId=m.StudentId WHERE p.GradYear>0
 GROUP BY m.StudentId,p.N,p.Dept,p.Study,p.GradYear
 ), Cohort AS (
 SELECT *,ROW_NUMBER() OVER(PARTITION BY Dept,Study,GradYear ORDER BY GPA DESC,N) Rnk,
 MAX(GPA) OVER(PARTITION BY Dept,Study,GradYear) FirstGPA,COUNT(*) OVER(PARTITION BY Dept,Study,GradYear) CohortSize FROM AvgGrade
 )
 INSERT dbo.Graduates(StudentId,NameAr,NameEn,Photo,BirthAr,BirthEn,DepartmentId,AdmissionYear,GraduationYear,StudyTypeId,ExamRoundId,GPA,RankNo,FirstGPA,GraduateCount,OrderId,ApprovedBy)
 SELECT st.Id,st.NameAr,st.NameEn,CASE WHEN p.N%5<>0 THEN @photo END,CONCAT(YEAR(st.BirthDate),N' / ',pr.NameAr),CONCAT(YEAR(st.BirthDate),N' / ',pr.NameEn),st.DepartmentId,st.AdmissionYear,st.GraduationYear,st.StudyTypeId,st.ExamRoundId,co.GPA,co.Rnk,co.FirstGPA,co.CohortSize,CASE WHEN p.N%7<>0 THEN o.Id END,@u
 FROM Cohort co JOIN dbo.Students st ON st.Id=co.StudentId JOIN @people p ON p.N=co.N JOIN dbo.Provinces pr ON pr.Id=st.ProvinceId
 JOIN dbo.UniversityOrders o ON o.OrderNo=CONCAT(N'DEMO-GRAD-',p.GradYear,N'-',p.Dept,N'-',p.Study);
 UPDATE s SET GPA=ROUND(g.GPA,2),RankNo=g.RankNo,GraduateCount=g.GraduateCount,GradeScaleId=gs.Id
 FROM dbo.Students s JOIN dbo.Graduates g ON g.StudentId=s.Id OUTER APPLY(SELECT TOP(1) Id FROM dbo.GradeScales WHERE ROUND(g.GPA,2) BETWEEN MinScore AND MaxScore ORDER BY MinScore DESC)gs;
 INSERT dbo.OrderStudents(OrderId,StudentId) SELECT OrderId,StudentId FROM dbo.Graduates WHERE OrderId IS NOT NULL;
 INSERT dbo.StudentEvents(StudentId,StateId,OrderId,ByUser)
 SELECT s.Id,s.StatusId,g.OrderId,@u FROM dbo.Students s LEFT JOIN dbo.Graduates g ON g.StudentId=s.Id;
 -- Attachment rules and sample files are non-official, intentionally incomplete in a subset.
 INSERT dbo.FileRules(DepartmentId,Category)
 SELECT d.Id,x.Category FROM dbo.Departments d CROSS JOIN(VALUES(N'البطاقة الوطنية 1'),(N'بطاقة السكن 1'),(N'الفحص الطبي'),(N'وثيقة الاعدادية 1'),(N'صحة صدور الوثيقة'))x(Category);
 INSERT dbo.StudentFiles(StudentId,Category,FileName,Content,AddedBy)
 SELECT m.StudentId,x.Category,CONCAT(N'DEMO-',m.N,N'-',x.FileCode,N'.pdf'),@pdf,@u
 FROM @map m JOIN @people p ON p.N=m.N CROSS JOIN(VALUES(N'البطاقة الوطنية 1',N'ID',1),(N'بطاقة السكن 1',N'ADDRESS',2),(N'الفحص الطبي',N'MEDICAL',3),(N'وثيقة الاعدادية 1',N'SCHOOL',4),(N'صحة صدور الوثيقة',N'VERIFY',5))x(Category,FileCode,Ord)
 WHERE p.GradYear>0 OR (m.N+x.Ord)%7<>0;
 INSERT dbo.StudentFiles(StudentId,Category,FileName,Content,AddedBy)
 SELECT m.StudentId,N'التدريب الصيفي 1',CONCAT(N'DEMO-',m.N,N'-TRAIN.pdf'),@pdf,@u FROM @map m JOIN @people p ON p.N=m.N WHERE p.Stage>=3 AND p.N%3<>0;
 INSERT dbo.GeneralFields(NameAr,ValueAr,ValueEn) VALUES(N'اسم المؤسسة',N'جامعة افتراضية للتدريب فقط',N'Demonstration University'),(N'تنبيه',N'بيانات تجريبية غير رسمية',N'FOR TESTING ONLY'),(N'الجهة المخاطبة',N'إلى من يهمه الأمر',N'To whom it may concern');
 INSERT dbo.Auditors(NameAr,NameEn,DepartmentId,DocumentTypeId,Duty,Slot)
 SELECT CONCAT(N'مدقق تجريبي — ',d.NameAr),CONCAT(N'Demo auditor — ',d.NameEn),d.Id,t.Id,N'تدقيق تجريبي',1 FROM dbo.Departments d CROSS JOIN dbo.DocumentTypes t;
""")
signers=[
('د. سامر نجيب (تجريبي)','Dr. Samer Najeeb (Demo)','Dean','Professor',1,'2020-01-01',None),
('د. هناء سالم (تجريبي)','Dr. Hanaa Salim (Demo)','AssistantDean','AssistantProfessor',1,'2020-01-01',None),
('أ. رائد ماجد (تجريبي)','Raed Majid (Demo)','Registrar','Lecturer',1,'2020-01-01',None),
('أ. نور كريم (تجريبي)','Noor Karim (Demo)','DocumentOfficer','AssistantLecturer',1,'2020-01-01',None),
('د. عادل جواد (تجريبي)','Dr. Adil Jawad (Demo)','Head','AssistantProfessor',1,'2020-01-01',None),
('د. سارة نزار (تجريبي)','Dr. Sara Nizar (Demo)','Head','Lecturer',1,'2020-01-01',None),
('أ. ياسر حامد (تجريبي)','Yasir Hamid (Demo)','SeniorAuditor','Lecturer',1,'2020-01-01',None),
('د. مسؤولة سابقة (تجريبي)','Former officer (Demo)','Registrar','Professor',1,'2018-01-01','2020-12-31'),
('موظف معطل (تجريبي)','Inactive officer (Demo)','DocumentOfficer','Lecturer',0,'2020-01-01',None)]
s.append("""INSERT dbo.Signatories(NameAr,NameEn,PositionId,AcademicTitleId,TitleAr,TitleEn,Active,EffectiveFrom,EffectiveTo)
 SELECT x.Ar,x.En,p.Id,a.Id,p.Ar,p.En,x.Active,CONVERT(date,x.FromDate),CONVERT(date,x.ToDate)
 FROM(VALUES
"""+rows(signers)+""")x(Ar,En,Pos,Academic,Active,FromDate,ToDate)
 JOIN @ref p ON p.Tbl=N'Positions' AND p.Code=x.Pos JOIN @ref a ON a.Tbl=N'AcademicTitles' AND a.Code=x.Academic;
 DECLARE @tid int;
""")
for name,code,lang,fname,original,bound,defs in templates:
    s.append("INSERT dbo.Templates(Name,Language,OriginalName,Content,BoundContent,DocumentTypeId,VersionNo,Active,Audience,PersonScope) SELECT "+','.join([q(name),q(lang),q(fname),hexdata(original),hexdata(bound)])+",Id,1,1,'All',"+q('Students' if code=='StudyProof' else 'Graduates')+" FROM dbo.DocumentTypes WHERE Code="+q(code)+";\n SET @tid=CONVERT(int,SCOPE_IDENTITY());\n")
    s.append("INSERT dbo.TemplateVariables(TemplateId,Token,Label,DataType,Language,SourceKey,Required,Options,SortOrder) SELECT @tid,x.Token,x.Label,x.DataType,x.Language,x.SourceKey,x.Required,x.Options,x.SortOrder FROM(VALUES\n"+rows(defs)+")x(Token,Label,DataType,Language,SourceKey,Required,Options,SortOrder);\n")
    s.append("INSERT dbo.TemplateSignatories(TemplateId,Slot,PositionId) SELECT @tid,x.Slot,r.Id FROM(VALUES (1,N'Registrar'),(2,N'Dean'))x(Slot,Code) JOIN @ref r ON r.Tbl=N'Positions' AND r.Code=x.Code;\n")
s.append("""IF (SELECT COUNT(*) FROM dbo.Students)<>1000 OR (SELECT COUNT(*) FROM dbo.Graduates)<>400 OR (SELECT COUNT(*) FROM dbo.Templates)<>8 OR (SELECT COUNT(*) FROM dbo.Signatories)<>9 OR (SELECT COUNT(*) FROM dbo.Courses)<>24752 OR (SELECT COUNT(*) FROM dbo.Subjects)<>160 THROW 51000,N'بيانات غير متكاملة',1;
 IF EXISTS(SELECT 1 FROM dbo.Graduates WHERE RankNo>GraduateCount OR GPA>FirstGPA OR (RankNo=1 AND GPA<>FirstGPA)) THROW 51000,N'خلل في التسلسل',1;
 INSERT dbo.Settings(KeyName,ValueText) VALUES(N'DemoSeedVersion',N'6.3');
 INSERT dbo.AuditLog(UserId,ActionName,Details) VALUES(@u,N'DEMO dataset created',N'1000 synthetic persons, 600 current records and 400 graduate records; training only.');
 COMMIT;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
END CATCH;
SELECT (SELECT COUNT(*) FROM dbo.Students WHERE NOT EXISTS(SELECT 1 FROM dbo.Graduates g WHERE g.StudentId=Students.Id)) CurrentStudents,
 (SELECT COUNT(*) FROM dbo.Graduates) Graduates,(SELECT COUNT(*) FROM dbo.Courses) CourseRows,
 (SELECT COUNT(*) FROM dbo.Subjects) Subjects,(SELECT COUNT(*) FROM dbo.Departments) Departments,(SELECT COUNT(*) FROM dbo.Signatories) Signatories,
 (SELECT COUNT(*) FROM dbo.StudentFiles) Attachments,(SELECT COUNT(*) FROM dbo.Templates) Templates,
 (SELECT COUNT(*) FROM dbo.Graduates WHERE OrderId IS NULL) GraduatesWithoutOrder;
""")
(ROOT/'02_Populate_Demo_Data.sql').write_text('\n'.join(s),encoding='utf-8-sig')
(ROOT/'03_Verify_Demo_Data.sql').write_text("""USE [HucDoc_Demo];
GO
IF DB_NAME()<>N'HucDoc_Demo' THROW 51000,N'Demo database only',1;
SELECT (SELECT COUNT(*) FROM dbo.Students) People,(SELECT COUNT(*) FROM dbo.Students s WHERE NOT EXISTS(SELECT 1 FROM dbo.Graduates g WHERE g.StudentId=s.Id)) Students,(SELECT COUNT(*) FROM dbo.Graduates) Graduates,(SELECT COUNT(*) FROM dbo.Courses) Grades,(SELECT COUNT(*) FROM dbo.Subjects) Subjects,(SELECT COUNT(*) FROM dbo.Templates) ActiveTemplates,(SELECT COUNT(*) FROM dbo.Graduates WHERE OrderId IS NULL) WithoutOrder;
SELECT d.NameAr,COUNT(*) People,SUM(CASE WHEN g.StudentId IS NOT NULL THEN 1 ELSE 0 END) Graduates FROM dbo.Students s JOIN dbo.Departments d ON d.Id=s.DepartmentId LEFT JOIN dbo.Graduates g ON g.StudentId=s.Id GROUP BY d.NameAr;
SELECT COUNT(*) InvalidGraduates FROM dbo.Graduates WHERE GPA>FirstGPA OR RankNo>GraduateCount OR (RankNo=1 AND GPA<>FirstGPA);
""",encoding='utf-8-sig')
# Deliver an independent structured inventory of intended synthetic records for testing before SQL execution.
expected={'people':len(people),'students':sum(p[7]==0 for p in people),'graduates':sum(p[7]>0 for p in people),'subjects':len(subjects),'departments':len(departments),'signatories':len(signers),'templates':len(templates),'courses':sum(p[6]*8 for p in people),'graduate_without_order':sum(p[7]>0 and p[0]%7==0 for p in people)}
assert expected['people']==1000 and expected['students']==600 and expected['graduates']==400
(ROOT/'EXPECTED_COUNTS.json').write_text(json.dumps(expected,indent=2),encoding='utf-8')
print(expected)
