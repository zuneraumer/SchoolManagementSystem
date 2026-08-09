-- SchoolManagment SQL Schema (reference)
-- Runtime schema is applied via EF Core migrations (Database.Migrate on startup).

IF DB_ID(N'SchoolManagmentDb') IS NULL
BEGIN
    CREATE DATABASE SchoolManagmentDb;
END
GO

USE SchoolManagmentDb;
GO

-- Identity tables (created by ASP.NET Core Identity / EF migrations)
CREATE TABLE Roles (
    Id NVARCHAR(450) NOT NULL PRIMARY KEY,
    Name NVARCHAR(256) NULL,
    NormalizedName NVARCHAR(256) NULL,
    ConcurrencyStamp NVARCHAR(MAX) NULL
);

CREATE TABLE Users (
    Id NVARCHAR(450) NOT NULL PRIMARY KEY,
    UserName NVARCHAR(256) NULL,
    NormalizedUserName NVARCHAR(256) NULL,
    Email NVARCHAR(256) NULL,
    NormalizedEmail NVARCHAR(256) NULL,
    EmailConfirmed BIT NOT NULL,
    PasswordHash NVARCHAR(MAX) NULL,
    SecurityStamp NVARCHAR(MAX) NULL,
    ConcurrencyStamp NVARCHAR(MAX) NULL,
    PhoneNumber NVARCHAR(MAX) NULL,
    PhoneNumberConfirmed BIT NOT NULL,
    TwoFactorEnabled BIT NOT NULL,
    LockoutEnd DATETIMEOFFSET NULL,
    LockoutEnabled BIT NOT NULL,
    AccessFailedCount INT NOT NULL
);

CREATE TABLE UserRoles (
    UserId NVARCHAR(450) NOT NULL,
    RoleId NVARCHAR(450) NOT NULL,
    CONSTRAINT PK_UserRoles PRIMARY KEY (UserId, RoleId),
    CONSTRAINT FK_UserRoles_Users FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE,
    CONSTRAINT FK_UserRoles_Roles FOREIGN KEY (RoleId) REFERENCES Roles(Id) ON DELETE CASCADE
);

CREATE TABLE UserClaims (
    Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    UserId NVARCHAR(450) NOT NULL,
    ClaimType NVARCHAR(MAX) NULL,
    ClaimValue NVARCHAR(MAX) NULL,
    CONSTRAINT FK_UserClaims_Users FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
);

CREATE TABLE UserLogins (
    LoginProvider NVARCHAR(450) NOT NULL,
    ProviderKey NVARCHAR(450) NOT NULL,
    ProviderDisplayName NVARCHAR(MAX) NULL,
    UserId NVARCHAR(450) NOT NULL,
    CONSTRAINT PK_UserLogins PRIMARY KEY (LoginProvider, ProviderKey),
    CONSTRAINT FK_UserLogins_Users FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
);

CREATE TABLE RoleClaims (
    Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    RoleId NVARCHAR(450) NOT NULL,
    ClaimType NVARCHAR(MAX) NULL,
    ClaimValue NVARCHAR(MAX) NULL,
    CONSTRAINT FK_RoleClaims_Roles FOREIGN KEY (RoleId) REFERENCES Roles(Id) ON DELETE CASCADE
);

CREATE TABLE UserTokens (
    UserId NVARCHAR(450) NOT NULL,
    LoginProvider NVARCHAR(450) NOT NULL,
    Name NVARCHAR(450) NOT NULL,
    Value NVARCHAR(MAX) NULL,
    CONSTRAINT PK_UserTokens PRIMARY KEY (UserId, LoginProvider, Name),
    CONSTRAINT FK_UserTokens_Users FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
);

CREATE TABLE Classes (
    Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name NVARCHAR(100) NOT NULL,
    Section NVARCHAR(20) NULL,
    Description NVARCHAR(250) NULL,
    CreatedAt DATETIME2 NOT NULL,
    CONSTRAINT UQ_Classes_Name_Section UNIQUE (Name, Section)
);

CREATE TABLE Subjects (
    Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ClassId INT NOT NULL,
    Name NVARCHAR(100) NOT NULL,
    Code NVARCHAR(20) NULL,
    MaxMarks DECIMAL(18,2) NOT NULL,
    CONSTRAINT FK_Subjects_Classes FOREIGN KEY (ClassId) REFERENCES Classes(Id) ON DELETE CASCADE
);

CREATE TABLE Students (
    Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    FirstName NVARCHAR(50) NOT NULL,
    LastName NVARCHAR(50) NOT NULL,
    RollNumber NVARCHAR(30) NOT NULL,
    Email NVARCHAR(100) NULL,
    Phone NVARCHAR(20) NULL,
    ClassId INT NOT NULL,
    RegisteredAt DATETIME2 NOT NULL,
    CONSTRAINT UQ_Students_RollNumber UNIQUE (RollNumber),
    CONSTRAINT FK_Students_Classes FOREIGN KEY (ClassId) REFERENCES Classes(Id)
);

CREATE TABLE StudentSubjects (
    StudentId INT NOT NULL,
    SubjectId INT NOT NULL,
    CONSTRAINT PK_StudentSubjects PRIMARY KEY (StudentId, SubjectId),
    CONSTRAINT FK_StudentSubjects_Students FOREIGN KEY (StudentId) REFERENCES Students(Id) ON DELETE CASCADE,
    CONSTRAINT FK_StudentSubjects_Subjects FOREIGN KEY (SubjectId) REFERENCES Subjects(Id)
);

CREATE TABLE Marks (
    Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    StudentId INT NOT NULL,
    SubjectId INT NOT NULL,
    ClassId INT NOT NULL,
    ObtainedMarks DECIMAL(18,2) NOT NULL,
    ExamName NVARCHAR(100) NOT NULL,
    ExamDate DATETIME2 NOT NULL,
    Remarks NVARCHAR(250) NULL,
    CONSTRAINT FK_Marks_Students FOREIGN KEY (StudentId) REFERENCES Students(Id) ON DELETE CASCADE,
    CONSTRAINT FK_Marks_Subjects FOREIGN KEY (SubjectId) REFERENCES Subjects(Id),
    CONSTRAINT FK_Marks_Classes FOREIGN KEY (ClassId) REFERENCES Classes(Id)
);
