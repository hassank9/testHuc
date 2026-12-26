USE [HucDoc_Demo];
GO
IF DB_NAME()<>N'HucDoc_Demo' THROW 51000,N'Demo database only',1;
SELECT (SELECT COUNT(*) FROM dbo.Students) People,(SELECT COUNT(*) FROM dbo.Students s WHERE NOT EXISTS(SELECT 1 FROM dbo.Graduates g WHERE g.StudentId=s.Id)) Students,(SELECT COUNT(*) FROM dbo.Graduates) Graduates,(SELECT COUNT(*) FROM dbo.Courses) Grades,(SELECT COUNT(*) FROM dbo.Subjects) Subjects,(SELECT COUNT(*) FROM dbo.Templates) ActiveTemplates,(SELECT COUNT(*) FROM dbo.Graduates WHERE OrderId IS NULL) WithoutOrder;
SELECT d.NameAr,COUNT(*) People,SUM(CASE WHEN g.StudentId IS NOT NULL THEN 1 ELSE 0 END) Graduates FROM dbo.Students s JOIN dbo.Departments d ON d.Id=s.DepartmentId LEFT JOIN dbo.Graduates g ON g.StudentId=s.Id GROUP BY d.NameAr;
SELECT COUNT(*) InvalidGraduates FROM dbo.Graduates WHERE GPA>FirstGPA OR RankNo>GraduateCount OR (RankNo=1 AND GPA<>FirstGPA);
