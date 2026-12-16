SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

CREATE TABLE [AspNetRoles] (
    [Id] uniqueidentifier NOT NULL,
    [Name] nvarchar(256) NULL,
    [NormalizedName] nvarchar(256) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [Dersler] (
    [Id] uniqueidentifier NOT NULL,
    [Tur] int NOT NULL,
    [HedefBolum] nvarchar(128) NOT NULL,
    [KaynakAnaDal] nvarchar(128) NULL,
    [Kod] nvarchar(50) NOT NULL,
    [Ad] nvarchar(250) NOT NULL,
    [Akts] decimal(6,2) NOT NULL,
    [EtkinMi] bit NOT NULL,
    CONSTRAINT [PK_Dersler] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Ders_Akts] CHECK ([Akts] >= 0),
    CONSTRAINT [CK_Ders_Kaynak] CHECK (([Tur] = 1 AND [KaynakAnaDal] IS NOT NULL AND LEN(LTRIM(RTRIM([KaynakAnaDal]))) > 0) OR ([Tur] = 2 AND [KaynakAnaDal] IS NULL)),
    CONSTRAINT [CK_Ders_Tur] CHECK ([Tur] IN (1, 2))
);
GO

CREATE TABLE [Donemler] (
    [Id] uniqueidentifier NOT NULL,
    [AkademikYilBaslangici] int NOT NULL,
    [Yariyil] int NOT NULL,
    [Ad] nvarchar(80) NOT NULL,
    [Kod] nvarchar(40) NOT NULL,
    [BaslangicTarihi] date NOT NULL,
    [BitisTarihi] date NOT NULL,
    [IslemDonemiMi] bit NOT NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_Donemler] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Donem_Tarih] CHECK ([BaslangicTarihi] <= [BitisTarihi]),
    CONSTRAINT [CK_Donem_Yariyil] CHECK ([Yariyil] IN (1, 2)),
    CONSTRAINT [CK_Donem_Yil] CHECK ([AkademikYilBaslangici] BETWEEN 1 AND 9998)
);
GO

CREATE TABLE [Kullanicilar] (
    [Id] uniqueidentifier NOT NULL,
    [OgrenciNo] nvarchar(9) NULL,
    [Ad] nvarchar(100) NULL,
    [Soyad] nvarchar(100) NULL,
    [KisiselEposta] nvarchar(256) NULL,
    [BekleyenKisiselEposta] nvarchar(256) NULL,
    [KisiselEpostaOnayliMi] bit NOT NULL,
    [AktifMi] bit NOT NULL,
    [IlkGirisAni] datetimeoffset NULL,
    [SonGirisAni] datetimeoffset NULL,
    [ParolaDegisikligiZorunlu] bit NOT NULL,
    [GeciciParolaBitisAni] datetimeoffset NULL,
    [UserName] nvarchar(256) NULL,
    [NormalizedUserName] nvarchar(256) NULL,
    [KurumsalEposta] nvarchar(256) NULL,
    [NormalizedEmail] nvarchar(256) NULL,
    [KurumsalEpostaOnayliMi] bit NOT NULL,
    [PasswordHash] nvarchar(max) NULL,
    [SecurityStamp] nvarchar(max) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    [PhoneNumber] nvarchar(max) NULL,
    [PhoneNumberConfirmed] bit NOT NULL,
    [TwoFactorEnabled] bit NOT NULL,
    [LockoutEnd] datetimeoffset NULL,
    [LockoutEnabled] bit NOT NULL,
    [AccessFailedCount] int NOT NULL,
    CONSTRAINT [PK_Kullanicilar] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Kullanici_KisiselEpostaOnayi] CHECK ([KisiselEpostaOnayliMi] = 0 OR [KisiselEposta] IS NOT NULL),
    CONSTRAINT [CK_Kullanici_OgrenciGeciciParolaYok] CHECK ([OgrenciNo] IS NULL OR ([ParolaDegisikligiZorunlu] = 0 AND [GeciciParolaBitisAni] IS NULL)),
    CONSTRAINT [CK_Kullanici_OgrenciNo] CHECK ([OgrenciNo] IS NULL OR (DATALENGTH([OgrenciNo]) = 18 AND [OgrenciNo] COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^0-9]%' AND [UserName] IS NOT NULL AND DATALENGTH([UserName]) = 18 AND [UserName] COLLATE Latin1_General_100_BIN2 = [OgrenciNo] COLLATE Latin1_General_100_BIN2))
);
GO

CREATE TABLE [AspNetRoleClaims] (
    [Id] int NOT NULL IDENTITY,
    [RoleId] uniqueidentifier NOT NULL,
    [ClaimType] nvarchar(max) NULL,
    [ClaimValue] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [AspNetUserClaims] (
    [Id] int NOT NULL IDENTITY,
    [UserId] uniqueidentifier NOT NULL,
    [ClaimType] nvarchar(max) NULL,
    [ClaimValue] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetUserClaims_Kullanicilar_UserId] FOREIGN KEY ([UserId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [AspNetUserLogins] (
    [LoginProvider] nvarchar(450) NOT NULL,
    [ProviderKey] nvarchar(450) NOT NULL,
    [ProviderDisplayName] nvarchar(max) NULL,
    [UserId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
    CONSTRAINT [FK_AspNetUserLogins_Kullanicilar_UserId] FOREIGN KEY ([UserId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [AspNetUserRoles] (
    [UserId] uniqueidentifier NOT NULL,
    [RoleId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
    CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_AspNetUserRoles_Kullanicilar_UserId] FOREIGN KEY ([UserId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [AspNetUserTokens] (
    [UserId] uniqueidentifier NOT NULL,
    [LoginProvider] nvarchar(450) NOT NULL,
    [Name] nvarchar(450) NOT NULL,
    [Value] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
    CONSTRAINT [FK_AspNetUserTokens_Kullanicilar_UserId] FOREIGN KEY ([UserId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [DegisiklikGecmisi] (
    [Id] uniqueidentifier NOT NULL,
    [VarlikTuru] nvarchar(80) NOT NULL,
    [VarlikAnahtari] nvarchar(200) NOT NULL,
    [Islem] nvarchar(100) NOT NULL,
    [OncekiDeger] nvarchar(max) NULL,
    [YeniDeger] nvarchar(max) NULL,
    [YapanKullaniciId] uniqueidentifier NOT NULL,
    [IslemAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_DegisiklikGecmisi] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DegisiklikGecmisi_Kullanicilar_YapanKullaniciId] FOREIGN KEY ([YapanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [DersSablonlari] (
    [Id] uniqueidentifier NOT NULL,
    [Tur] int NOT NULL,
    [HedefBolum] nvarchar(128) NOT NULL,
    [KaynakAnaDal] nvarchar(128) NULL,
    [Ad] nvarchar(200) NOT NULL,
    [EtkinMi] bit NOT NULL,
    [OlusturanKullaniciId] uniqueidentifier NOT NULL,
    [OlusturulmaAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_DersSablonlari] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Sablon_Kaynak] CHECK (([Tur] = 1 AND [KaynakAnaDal] IS NOT NULL AND LEN(LTRIM(RTRIM([KaynakAnaDal]))) > 0) OR ([Tur] = 2 AND [KaynakAnaDal] IS NULL)),
    CONSTRAINT [CK_Sablon_Tur] CHECK ([Tur] IN (1, 2)),
    CONSTRAINT [FK_DersSablonlari_Kullanicilar_OlusturanKullaniciId] FOREIGN KEY ([OlusturanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [EpostaGonderimKayitlari] (
    [Id] uniqueidentifier NOT NULL,
    [KullaniciId] uniqueidentifier NOT NULL,
    [Saglayici] nvarchar(40) NOT NULL,
    [Alici] nvarchar(256) NOT NULL,
    [Konu] nvarchar(250) NOT NULL,
    [GonderimAni] datetimeoffset NOT NULL,
    [Durum] int NOT NULL,
    [HataOzeti] nvarchar(2000) NULL,
    CONSTRAINT [PK_EpostaGonderimKayitlari] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Eposta_Durum] CHECK ([Durum] IN (1, 2)),
    CONSTRAINT [FK_EpostaGonderimKayitlari_Kullanicilar_KullaniciId] FOREIGN KEY ([KullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [KosulKumeleri] (
    [Id] uniqueidentifier NOT NULL,
    [ProgramTuru] int NOT NULL,
    [Kapsam] int NOT NULL,
    [YururlukBaslangici] date NOT NULL,
    [YururlukBitisi] date NULL,
    [EtkinMi] bit NOT NULL,
    [OlusturanKullaniciId] uniqueidentifier NOT NULL,
    [OlusturulmaAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_KosulKumeleri] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_KosulKumesi_Kapsam] CHECK ([ProgramTuru] IN (1, 2) AND [Kapsam] IN (1, 2, 3)),
    CONSTRAINT [CK_KosulKumesi_Tarih] CHECK ([YururlukBitisi] IS NULL OR [YururlukBaslangici] <= [YururlukBitisi]),
    CONSTRAINT [FK_KosulKumeleri_Kullanicilar_OlusturanKullaniciId] FOREIGN KEY ([OlusturanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [OgrenciProgramlari] (
    [Id] uniqueidentifier NOT NULL,
    [OgrenciId] uniqueidentifier NOT NULL,
    [Tur] int NOT NULL,
    [HedefBolum] nvarchar(128) NOT NULL,
    [KaynakAnaDal] nvarchar(128) NOT NULL,
    [BaslangicTarihi] date NOT NULL,
    [AktifMi] bit NOT NULL,
    [DegisiklikAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_OgrenciProgramlari] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Program_Hedef] CHECK ([HedefBolum] = N'Bilgisayar Mühendisliği'),
    CONSTRAINT [CK_Program_Tur] CHECK ([Tur] IN (1, 2)),
    CONSTRAINT [FK_OgrenciProgramlari_Kullanicilar_OgrenciId] FOREIGN KEY ([OgrenciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [SohbetMesajlari] (
    [Id] uniqueidentifier NOT NULL,
    [OgrenciId] uniqueidentifier NOT NULL,
    [GonderenKullaniciId] uniqueidentifier NOT NULL,
    [Metin] nvarchar(max) NOT NULL,
    [GonderimAni] datetimeoffset NOT NULL,
    [OkunmaAni] datetimeoffset NULL,
    CONSTRAINT [PK_SohbetMesajlari] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SohbetMesajlari_Kullanicilar_GonderenKullaniciId] FOREIGN KEY ([GonderenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SohbetMesajlari_Kullanicilar_OgrenciId] FOREIGN KEY ([OgrenciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [SablonDersleri] (
    [SablonId] uniqueidentifier NOT NULL,
    [DersId] uniqueidentifier NOT NULL,
    [MufredatYariyili] int NOT NULL,
    [Tur] int NOT NULL,
    [EtkinMi] bit NOT NULL,
    CONSTRAINT [PK_SablonDersleri] PRIMARY KEY ([SablonId], [DersId]),
    CONSTRAINT [CK_SablonDersi_Tur] CHECK ([Tur] IN (1, 2, 3)),
    CONSTRAINT [CK_SablonDersi_Yariyil] CHECK ([MufredatYariyili] >= 1),
    CONSTRAINT [FK_SablonDersleri_DersSablonlari_SablonId] FOREIGN KEY ([SablonId]) REFERENCES [DersSablonlari] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SablonDersleri_Dersler_DersId] FOREIGN KEY ([DersId]) REFERENCES [Dersler] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [SecmeliGereklilikleri] (
    [Id] uniqueidentifier NOT NULL,
    [SablonId] uniqueidentifier NOT NULL,
    [MufredatYariyili] int NOT NULL,
    [Tur] int NOT NULL,
    [GerekenSayi] int NOT NULL,
    CONSTRAINT [PK_SecmeliGereklilikleri] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Secmeli_Sayi] CHECK ([GerekenSayi] >= 0 AND [MufredatYariyili] >= 1),
    CONSTRAINT [CK_Secmeli_Tur] CHECK ([Tur] IN (1, 2)),
    CONSTRAINT [FK_SecmeliGereklilikleri_DersSablonlari_SablonId] FOREIGN KEY ([SablonId]) REFERENCES [DersSablonlari] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [KosulDegerleri] (
    [Id] uniqueidentifier NOT NULL,
    [KosulKumesiId] uniqueidentifier NOT NULL,
    [KuralKodu] nvarchar(80) NOT NULL,
    [NormalEsik] decimal(3,2) NULL,
    [AltEsik] decimal(3,2) NULL,
    [ReferansDegeri] decimal(12,2) NULL,
    [IzinSayisi] int NULL,
    [IzinTuru] int NULL,
    [ArdisikDonemSayisi] int NULL,
    [DegerlendirmeTuru] int NOT NULL,
    [EtkinMi] bit NOT NULL,
    CONSTRAINT [PK_KosulDegerleri] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_KosulDegerleri_KosulKumesiId_KuralKodu] UNIQUE ([KosulKumesiId], [KuralKodu]),
    CONSTRAINT [CK_Kosul_Esikler] CHECK (([NormalEsik] IS NULL OR [NormalEsik] BETWEEN 0 AND 4) AND ([AltEsik] IS NULL OR [AltEsik] BETWEEN 0 AND 4) AND ([AltEsik] IS NULL OR ([NormalEsik] IS NOT NULL AND [AltEsik] <= [NormalEsik]))),
    CONSTRAINT [CK_Kosul_Izin] CHECK (([IzinSayisi] IS NULL OR [IzinSayisi] >= 0) AND ([ArdisikDonemSayisi] IS NULL OR [ArdisikDonemSayisi] >= 1) AND ([IzinTuru] IS NULL OR [IzinTuru] IN (1, 2))),
    CONSTRAINT [CK_Kosul_Kullanim] CHECK ([DegerlendirmeTuru] IN (1, 2)),
    CONSTRAINT [FK_KosulDegerleri_KosulKumeleri_KosulKumesiId] FOREIGN KEY ([KosulKumesiId]) REFERENCES [KosulKumeleri] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [DersSecimleri] (
    [Id] uniqueidentifier NOT NULL,
    [ProgramId] uniqueidentifier NOT NULL,
    [DonemId] uniqueidentifier NOT NULL,
    [SablonId] uniqueidentifier NOT NULL,
    [GonderimAni] datetimeoffset NOT NULL,
    [GonderenKullaniciId] uniqueidentifier NOT NULL,
    [Durum] int NOT NULL,
    [OnaylayanKullaniciId] uniqueidentifier NULL,
    [OnayAni] datetimeoffset NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DersSecimleri] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_DersSecimleri_Id_ProgramId] UNIQUE ([Id], [ProgramId]),
    CONSTRAINT [AK_DersSecimleri_Id_ProgramId_DonemId_SablonId] UNIQUE ([Id], [ProgramId], [DonemId], [SablonId]),
    CONSTRAINT [CK_DersSecimi_Onay] CHECK (([Durum] = 1 AND [OnaylayanKullaniciId] IS NULL AND [OnayAni] IS NULL) OR ([Durum] = 2 AND [OnaylayanKullaniciId] IS NOT NULL AND [OnayAni] IS NOT NULL)),
    CONSTRAINT [FK_DersSecimleri_DersSablonlari_SablonId] FOREIGN KEY ([SablonId]) REFERENCES [DersSablonlari] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersSecimleri_Donemler_DonemId] FOREIGN KEY ([DonemId]) REFERENCES [Donemler] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersSecimleri_Kullanicilar_GonderenKullaniciId] FOREIGN KEY ([GonderenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersSecimleri_Kullanicilar_OnaylayanKullaniciId] FOREIGN KEY ([OnaylayanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersSecimleri_OgrenciProgramlari_ProgramId] FOREIGN KEY ([ProgramId]) REFERENCES [OgrenciProgramlari] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [EvrakGonderimleri] (
    [Id] uniqueidentifier NOT NULL,
    [ProgramId] uniqueidentifier NOT NULL,
    [DonemId] uniqueidentifier NOT NULL,
    [GonderenKullaniciId] uniqueidentifier NOT NULL,
    [GonderimAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_EvrakGonderimleri] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_EvrakGonderimleri_Id_ProgramId] UNIQUE ([Id], [ProgramId]),
    CONSTRAINT [FK_EvrakGonderimleri_Donemler_DonemId] FOREIGN KEY ([DonemId]) REFERENCES [Donemler] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_EvrakGonderimleri_Kullanicilar_GonderenKullaniciId] FOREIGN KEY ([GonderenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_EvrakGonderimleri_OgrenciProgramlari_ProgramId] FOREIGN KEY ([ProgramId]) REFERENCES [OgrenciProgramlari] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [GanoKontrolKayitlari] (
    [Id] uniqueidentifier NOT NULL,
    [ProgramId] uniqueidentifier NOT NULL,
    [DonemId] uniqueidentifier NOT NULL,
    [Kapsam] int NOT NULL,
    [Gano] decimal(3,2) NOT NULL,
    [GirenKullaniciId] uniqueidentifier NOT NULL,
    [DuzeltenKullaniciId] uniqueidentifier NULL,
    [DegisiklikAni] datetimeoffset NOT NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_GanoKontrolKayitlari] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Gano_Deger] CHECK ([Gano] BETWEEN 0 AND 4),
    CONSTRAINT [CK_Gano_Kapsam] CHECK ([Kapsam] IN (1, 2, 3)),
    CONSTRAINT [FK_GanoKontrolKayitlari_Donemler_DonemId] FOREIGN KEY ([DonemId]) REFERENCES [Donemler] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_GanoKontrolKayitlari_Kullanicilar_DuzeltenKullaniciId] FOREIGN KEY ([DuzeltenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_GanoKontrolKayitlari_Kullanicilar_GirenKullaniciId] FOREIGN KEY ([GirenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_GanoKontrolKayitlari_OgrenciProgramlari_ProgramId] FOREIGN KEY ([ProgramId]) REFERENCES [OgrenciProgramlari] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [SablonDonemDersleri] (
    [SablonId] uniqueidentifier NOT NULL,
    [DonemId] uniqueidentifier NOT NULL,
    [DersId] uniqueidentifier NOT NULL,
    [SecimeAcikMi] bit NOT NULL,
    [OgretimElemani] nvarchar(200) NULL,
    [DegistirenKullaniciId] uniqueidentifier NULL,
    [DegisiklikAni] datetimeoffset NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_SablonDonemDersleri] PRIMARY KEY ([SablonId], [DonemId], [DersId]),
    CONSTRAINT [FK_SablonDonemDersleri_Donemler_DonemId] FOREIGN KEY ([DonemId]) REFERENCES [Donemler] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SablonDonemDersleri_Kullanicilar_DegistirenKullaniciId] FOREIGN KEY ([DegistirenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SablonDonemDersleri_SablonDersleri_SablonId_DersId] FOREIGN KEY ([SablonId], [DersId]) REFERENCES [SablonDersleri] ([SablonId], [DersId]) ON DELETE NO ACTION
);
GO

CREATE TABLE [Belgeler] (
    [Id] uniqueidentifier NOT NULL,
    [Kapsam] int NOT NULL,
    [Tur] nvarchar(80) NOT NULL,
    [ProgramId] uniqueidentifier NULL,
    [DersSecimiId] uniqueidentifier NULL,
    [EvrakGonderimiId] uniqueidentifier NULL,
    [YukleyenKullaniciId] uniqueidentifier NOT NULL,
    [YuklemeAni] datetimeoffset NOT NULL,
    [DosyaAdi] nvarchar(255) NULL,
    [IcerikTuru] nvarchar(100) NULL,
    [BoyutBayt] bigint NULL,
    [DepolamaAnahtari] nvarchar(128) NULL,
    [ResmiBaglanti] nvarchar(2048) NULL,
    [IcerikDurumu] int NOT NULL,
    [RowVersion] rowversion NOT NULL,
    [IcerikKaldirilmaAni] datetimeoffset NULL,
    [KaldiranKullaniciId] uniqueidentifier NULL,
    CONSTRAINT [PK_Belgeler] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Belge_Baglam] CHECK (([Kapsam] = 1 AND [ProgramId] IS NULL AND [DersSecimiId] IS NULL AND [EvrakGonderimiId] IS NULL) OR ([Kapsam] = 2 AND [ProgramId] IS NOT NULL AND (([DersSecimiId] IS NOT NULL AND [EvrakGonderimiId] IS NULL) OR ([DersSecimiId] IS NULL AND [EvrakGonderimiId] IS NOT NULL)))),
    CONSTRAINT [CK_Belge_IcerikDurumu] CHECK (([IcerikDurumu] IN (1, 2) AND [IcerikKaldirilmaAni] IS NULL AND [KaldiranKullaniciId] IS NULL) OR ([IcerikDurumu] = 3 AND [IcerikKaldirilmaAni] IS NOT NULL AND [KaldiranKullaniciId] IS NOT NULL)),
    CONSTRAINT [CK_Belge_Kaynak] CHECK (([ResmiBaglanti] IS NOT NULL AND [Kapsam] = 1 AND [ResmiBaglanti] LIKE N'https://%' AND [DepolamaAnahtari] IS NULL AND [DosyaAdi] IS NULL AND [IcerikTuru] IS NULL AND [BoyutBayt] IS NULL) OR ([ResmiBaglanti] IS NULL AND [DepolamaAnahtari] IS NOT NULL AND [DosyaAdi] IS NOT NULL AND [IcerikTuru] IS NOT NULL AND [BoyutBayt] IS NOT NULL AND [BoyutBayt] >= 0)),
    CONSTRAINT [FK_Belgeler_DersSecimleri_DersSecimiId_ProgramId] FOREIGN KEY ([DersSecimiId], [ProgramId]) REFERENCES [DersSecimleri] ([Id], [ProgramId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Belgeler_EvrakGonderimleri_EvrakGonderimiId_ProgramId] FOREIGN KEY ([EvrakGonderimiId], [ProgramId]) REFERENCES [EvrakGonderimleri] ([Id], [ProgramId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Belgeler_Kullanicilar_KaldiranKullaniciId] FOREIGN KEY ([KaldiranKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Belgeler_Kullanicilar_YukleyenKullaniciId] FOREIGN KEY ([YukleyenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Belgeler_OgrenciProgramlari_ProgramId] FOREIGN KEY ([ProgramId]) REFERENCES [OgrenciProgramlari] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [GanoKontrolSonuclari] (
    [Id] uniqueidentifier NOT NULL,
    [GanoKaydiId] uniqueidentifier NOT NULL,
    [KosulKumesiId] uniqueidentifier NOT NULL,
    [KuralKodu] nvarchar(80) NOT NULL,
    [SonucKodu] int NOT NULL,
    [Renk] int NULL,
    [GecmisEksikMi] bit NOT NULL,
    [KullanilanNormalEsik] decimal(3,2) NULL,
    [KullanilanAltEsik] decimal(3,2) NULL,
    [KullanilanIzinSayisi] int NULL,
    [KullanilanDusukDonemSayisi] int NULL,
    [KontrolEdenKullaniciId] uniqueidentifier NOT NULL,
    [KontrolAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_GanoKontrolSonuclari] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_GanoSonuc_Izin] CHECK (([KullanilanIzinSayisi] IS NULL OR [KullanilanIzinSayisi] >= 0) AND ([KullanilanDusukDonemSayisi] IS NULL OR [KullanilanDusukDonemSayisi] >= 0)),
    CONSTRAINT [CK_GanoSonuc_Renk] CHECK (([Renk] IS NOT NULL AND (([SonucKodu] = 1 AND [Renk] = 1) OR ([SonucKodu] = 2 AND [Renk] = 2) OR ([SonucKodu] = 3 AND [Renk] = 3))) OR ([SonucKodu] IN (4, 5) AND [Renk] IS NULL)),
    CONSTRAINT [FK_GanoKontrolSonuclari_GanoKontrolKayitlari_GanoKaydiId] FOREIGN KEY ([GanoKaydiId]) REFERENCES [GanoKontrolKayitlari] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_GanoKontrolSonuclari_KosulDegerleri_KosulKumesiId_KuralKodu] FOREIGN KEY ([KosulKumesiId], [KuralKodu]) REFERENCES [KosulDegerleri] ([KosulKumesiId], [KuralKodu]) ON DELETE NO ACTION,
    CONSTRAINT [FK_GanoKontrolSonuclari_Kullanicilar_KontrolEdenKullaniciId] FOREIGN KEY ([KontrolEdenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [DersSecimKalemleri] (
    [Id] uniqueidentifier NOT NULL,
    [ListeId] uniqueidentifier NOT NULL,
    [ProgramId] uniqueidentifier NOT NULL,
    [DonemId] uniqueidentifier NOT NULL,
    [SablonId] uniqueidentifier NOT NULL,
    [DersId] uniqueidentifier NOT NULL,
    [DersKoduKopyasi] nvarchar(50) NOT NULL,
    [DersAdiKopyasi] nvarchar(250) NOT NULL,
    [AktsKopyasi] decimal(6,2) NOT NULL,
    [OgretimElemaniKopyasi] nvarchar(200) NULL,
    [EkleyenKullaniciId] uniqueidentifier NOT NULL,
    [EklenmeAni] datetimeoffset NOT NULL,
    [DuzeltenKullaniciId] uniqueidentifier NULL,
    [DuzeltmeAni] datetimeoffset NULL,
    CONSTRAINT [PK_DersSecimKalemleri] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_DersKalemi_Akts] CHECK ([AktsKopyasi] >= 0),
    CONSTRAINT [FK_DersSecimKalemleri_DersSecimleri_ListeId_ProgramId_DonemId_SablonId] FOREIGN KEY ([ListeId], [ProgramId], [DonemId], [SablonId]) REFERENCES [DersSecimleri] ([Id], [ProgramId], [DonemId], [SablonId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersSecimKalemleri_Kullanicilar_DuzeltenKullaniciId] FOREIGN KEY ([DuzeltenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersSecimKalemleri_Kullanicilar_EkleyenKullaniciId] FOREIGN KEY ([EkleyenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersSecimKalemleri_SablonDonemDersleri_SablonId_DonemId_DersId] FOREIGN KEY ([SablonId], [DonemId], [DersId]) REFERENCES [SablonDonemDersleri] ([SablonId], [DonemId], [DersId]) ON DELETE NO ACTION
);
GO

CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
GO

CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL;
GO

CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
GO

CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
GO

CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
GO

CREATE INDEX [IX_Belgeler_DersSecimiId_ProgramId] ON [Belgeler] ([DersSecimiId], [ProgramId]);
GO

CREATE INDEX [IX_Belgeler_EvrakGonderimiId_ProgramId] ON [Belgeler] ([EvrakGonderimiId], [ProgramId]);
GO

CREATE INDEX [IX_Belgeler_KaldiranKullaniciId] ON [Belgeler] ([KaldiranKullaniciId]);
GO

CREATE INDEX [IX_Belgeler_ProgramId] ON [Belgeler] ([ProgramId]);
GO

CREATE INDEX [IX_Belgeler_YukleyenKullaniciId] ON [Belgeler] ([YukleyenKullaniciId]);
GO

CREATE INDEX [IX_DegisiklikGecmisi_VarlikTuru_VarlikAnahtari_IslemAni] ON [DegisiklikGecmisi] ([VarlikTuru], [VarlikAnahtari], [IslemAni]);
GO

CREATE INDEX [IX_DegisiklikGecmisi_YapanKullaniciId] ON [DegisiklikGecmisi] ([YapanKullaniciId]);
GO

CREATE UNIQUE INDEX [IX_Dersler_Tur_HedefBolum_KaynakAnaDal_Kod] ON [Dersler] ([Tur], [HedefBolum], [KaynakAnaDal], [Kod]);
GO

CREATE INDEX [IX_DersSablonlari_OlusturanKullaniciId] ON [DersSablonlari] ([OlusturanKullaniciId]);
GO

CREATE UNIQUE INDEX [IX_DersSablonlari_Tur_HedefBolum_KaynakAnaDal] ON [DersSablonlari] ([Tur], [HedefBolum], [KaynakAnaDal]) WHERE [EtkinMi] = 1;
GO

CREATE INDEX [IX_DersSecimKalemleri_DuzeltenKullaniciId] ON [DersSecimKalemleri] ([DuzeltenKullaniciId]);
GO

CREATE INDEX [IX_DersSecimKalemleri_EkleyenKullaniciId] ON [DersSecimKalemleri] ([EkleyenKullaniciId]);
GO

CREATE UNIQUE INDEX [IX_DersSecimKalemleri_ListeId_DersId] ON [DersSecimKalemleri] ([ListeId], [DersId]);
GO

CREATE INDEX [IX_DersSecimKalemleri_ListeId_ProgramId_DonemId_SablonId] ON [DersSecimKalemleri] ([ListeId], [ProgramId], [DonemId], [SablonId]);
GO

CREATE INDEX [IX_DersSecimKalemleri_SablonId_DonemId_DersId] ON [DersSecimKalemleri] ([SablonId], [DonemId], [DersId]);
GO

CREATE INDEX [IX_DersSecimleri_DonemId] ON [DersSecimleri] ([DonemId]);
GO

CREATE INDEX [IX_DersSecimleri_GonderenKullaniciId] ON [DersSecimleri] ([GonderenKullaniciId]);
GO

CREATE INDEX [IX_DersSecimleri_OnaylayanKullaniciId] ON [DersSecimleri] ([OnaylayanKullaniciId]);
GO

CREATE UNIQUE INDEX [IX_DersSecimleri_ProgramId_DonemId] ON [DersSecimleri] ([ProgramId], [DonemId]);
GO

CREATE INDEX [IX_DersSecimleri_SablonId] ON [DersSecimleri] ([SablonId]);
GO

CREATE UNIQUE INDEX [IX_Donemler_AkademikYilBaslangici_Yariyil] ON [Donemler] ([AkademikYilBaslangici], [Yariyil]);
GO

CREATE UNIQUE INDEX [IX_Donemler_IslemDonemiMi] ON [Donemler] ([IslemDonemiMi]) WHERE [IslemDonemiMi] = 1;
GO

CREATE INDEX [IX_EpostaGonderimKayitlari_KullaniciId] ON [EpostaGonderimKayitlari] ([KullaniciId]);
GO

CREATE INDEX [IX_EvrakGonderimleri_DonemId] ON [EvrakGonderimleri] ([DonemId]);
GO

CREATE INDEX [IX_EvrakGonderimleri_GonderenKullaniciId] ON [EvrakGonderimleri] ([GonderenKullaniciId]);
GO

CREATE INDEX [IX_EvrakGonderimleri_ProgramId] ON [EvrakGonderimleri] ([ProgramId]);
GO

CREATE INDEX [IX_GanoKontrolKayitlari_DonemId] ON [GanoKontrolKayitlari] ([DonemId]);
GO

CREATE INDEX [IX_GanoKontrolKayitlari_DuzeltenKullaniciId] ON [GanoKontrolKayitlari] ([DuzeltenKullaniciId]);
GO

CREATE INDEX [IX_GanoKontrolKayitlari_GirenKullaniciId] ON [GanoKontrolKayitlari] ([GirenKullaniciId]);
GO

CREATE UNIQUE INDEX [IX_GanoKontrolKayitlari_ProgramId_DonemId_Kapsam] ON [GanoKontrolKayitlari] ([ProgramId], [DonemId], [Kapsam]);
GO

CREATE UNIQUE INDEX [IX_GanoKontrolSonuclari_GanoKaydiId_KuralKodu] ON [GanoKontrolSonuclari] ([GanoKaydiId], [KuralKodu]);
GO

CREATE INDEX [IX_GanoKontrolSonuclari_KontrolEdenKullaniciId] ON [GanoKontrolSonuclari] ([KontrolEdenKullaniciId]);
GO

CREATE INDEX [IX_GanoKontrolSonuclari_KosulKumesiId_KuralKodu] ON [GanoKontrolSonuclari] ([KosulKumesiId], [KuralKodu]);
GO

CREATE INDEX [IX_KosulKumeleri_OlusturanKullaniciId] ON [KosulKumeleri] ([OlusturanKullaniciId]);
GO

CREATE INDEX [IX_KosulKumeleri_ProgramTuru_Kapsam_YururlukBaslangici_YururlukBitisi] ON [KosulKumeleri] ([ProgramTuru], [Kapsam], [YururlukBaslangici], [YururlukBitisi]);
GO

CREATE INDEX [EmailIndex] ON [Kullanicilar] ([NormalizedEmail]);
GO

CREATE UNIQUE INDEX [IX_Kullanicilar_OgrenciNo] ON [Kullanicilar] ([OgrenciNo]) WHERE [OgrenciNo] IS NOT NULL;
GO

CREATE UNIQUE INDEX [UserNameIndex] ON [Kullanicilar] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;
GO

CREATE UNIQUE INDEX [IX_OgrenciProgramlari_OgrenciId_HedefBolum] ON [OgrenciProgramlari] ([OgrenciId], [HedefBolum]) WHERE [AktifMi] = 1;
GO

CREATE UNIQUE INDEX [IX_OgrenciProgramlari_OgrenciId_Tur] ON [OgrenciProgramlari] ([OgrenciId], [Tur]) WHERE [AktifMi] = 1;
GO

CREATE INDEX [IX_SablonDersleri_DersId] ON [SablonDersleri] ([DersId]);
GO

CREATE INDEX [IX_SablonDonemDersleri_DegistirenKullaniciId] ON [SablonDonemDersleri] ([DegistirenKullaniciId]);
GO

CREATE INDEX [IX_SablonDonemDersleri_DonemId] ON [SablonDonemDersleri] ([DonemId]);
GO

CREATE INDEX [IX_SablonDonemDersleri_SablonId_DersId] ON [SablonDonemDersleri] ([SablonId], [DersId]);
GO

CREATE UNIQUE INDEX [IX_SecmeliGereklilikleri_SablonId_MufredatYariyili_Tur] ON [SecmeliGereklilikleri] ([SablonId], [MufredatYariyili], [Tur]);
GO

CREATE INDEX [IX_SohbetMesajlari_GonderenKullaniciId] ON [SohbetMesajlari] ([GonderenKullaniciId]);
GO

CREATE INDEX [IX_SohbetMesajlari_OgrenciId_GonderimAni] ON [SohbetMesajlari] ([OgrenciId], [GonderimAni]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261009133839_IlkVeriModeli', N'10.0.16');
GO

CREATE TABLE [KullaniciFotograflari] (
    [KullaniciId] uniqueidentifier NOT NULL,
    [JpegIcerik] varbinary(max) NOT NULL,
    [OnayAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_KullaniciFotograflari] PRIMARY KEY ([KullaniciId]),
    CONSTRAINT [CK_Fotograf_Boyut] CHECK (DATALENGTH([JpegIcerik]) BETWEEN 1 AND 1048576),
    CONSTRAINT [FK_KullaniciFotograflari_Kullanicilar_KullaniciId] FOREIGN KEY ([KullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261009194917_ProfilFotografi', N'10.0.16');
GO

CREATE TABLE [ProgramTakipNotlari] (
    [Id] uniqueidentifier NOT NULL,
    [ProgramId] uniqueidentifier NOT NULL,
    [Metin] nvarchar(2000) NOT NULL,
    [OlusturanKullaniciId] uniqueidentifier NOT NULL,
    [OlusturmaAni] datetimeoffset NOT NULL,
    [DuzeltenKullaniciId] uniqueidentifier NULL,
    [DuzenlemeAni] datetimeoffset NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_ProgramTakipNotlari] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_ProgramTakipNotu_Metin] CHECK (LEN(LTRIM(RTRIM([Metin]))) > 0),
    CONSTRAINT [FK_ProgramTakipNotlari_Kullanicilar_DuzeltenKullaniciId] FOREIGN KEY ([DuzeltenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProgramTakipNotlari_Kullanicilar_OlusturanKullaniciId] FOREIGN KEY ([OlusturanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProgramTakipNotlari_OgrenciProgramlari_ProgramId] FOREIGN KEY ([ProgramId]) REFERENCES [OgrenciProgramlari] ([Id]) ON DELETE NO ACTION
);
GO

CREATE INDEX [IX_ProgramTakipNotlari_DuzeltenKullaniciId] ON [ProgramTakipNotlari] ([DuzeltenKullaniciId]);
GO

CREATE INDEX [IX_ProgramTakipNotlari_OlusturanKullaniciId] ON [ProgramTakipNotlari] ([OlusturanKullaniciId]);
GO

CREATE INDEX [IX_ProgramTakipNotlari_ProgramId] ON [ProgramTakipNotlari] ([ProgramId]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261010221324_ProgramTakipNotlari', N'10.0.16');
GO

ALTER TABLE [ProgramTakipNotlari] ADD [SilenKullaniciId] uniqueidentifier NULL;
GO

ALTER TABLE [ProgramTakipNotlari] ADD [SilindiMi] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [ProgramTakipNotlari] ADD [SilmeAni] datetimeoffset NULL;
GO

CREATE INDEX [IX_ProgramTakipNotlari_SilenKullaniciId] ON [ProgramTakipNotlari] ([SilenKullaniciId]);
GO

ALTER TABLE [ProgramTakipNotlari] ADD CONSTRAINT [CK_ProgramTakipNotu_Silme] CHECK (([SilindiMi] = 0 AND [SilmeAni] IS NULL AND [SilenKullaniciId] IS NULL) OR ([SilindiMi] = 1 AND [SilmeAni] IS NOT NULL AND [SilenKullaniciId] IS NOT NULL));
GO

ALTER TABLE [ProgramTakipNotlari] ADD CONSTRAINT [FK_ProgramTakipNotlari_Kullanicilar_SilenKullaniciId] FOREIGN KEY ([SilenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261010230402_ProgramTakipNotuSilme', N'10.0.16');
GO

ALTER TABLE [Donemler] DROP CONSTRAINT [CK_Donem_Tarih];
GO

DECLARE @var nvarchar(max);
SELECT @var = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Donemler]') AND [c].[name] = N'BitisTarihi');
IF @var IS NOT NULL EXEC(N'ALTER TABLE [Donemler] DROP CONSTRAINT ' + @var + ';');
ALTER TABLE [Donemler] ALTER COLUMN [BitisTarihi] date NULL;
GO

DECLARE @var1 nvarchar(max);
SELECT @var1 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Donemler]') AND [c].[name] = N'BaslangicTarihi');
IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [Donemler] DROP CONSTRAINT ' + @var1 + ';');
ALTER TABLE [Donemler] ALTER COLUMN [BaslangicTarihi] date NULL;
GO

ALTER TABLE [Donemler] ADD CONSTRAINT [CK_Donem_Tarih] CHECK (([BaslangicTarihi] IS NULL AND [BitisTarihi] IS NULL) OR ([BaslangicTarihi] IS NOT NULL AND [BitisTarihi] IS NOT NULL AND [BaslangicTarihi] <= [BitisTarihi]));
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261011081409_TarihsizGanoDonemi', N'10.0.16');
GO

ALTER TABLE [SablonDersleri] ADD [Ad] nvarchar(250) NULL;
GO

ALTER TABLE [SablonDersleri] ADD [Akts] decimal(6,2) NULL;
GO

ALTER TABLE [SablonDersleri] ADD [Kod] nvarchar(50) NULL;
GO

ALTER TABLE [DersSablonlari] ADD [RowVersion] rowversion NOT NULL;
GO

UPDATE sd SET sd.[Kod] = d.[Kod], sd.[Ad] = d.[Ad], sd.[Akts] = d.[Akts] FROM [SablonDersleri] sd INNER JOIN [Dersler] d ON d.[Id] = sd.[DersId];
GO

CREATE UNIQUE INDEX [IX_SablonDersleri_SablonId_Kod] ON [SablonDersleri] ([SablonId], [Kod]) WHERE [EtkinMi] = 1 AND [Kod] IS NOT NULL;
GO

ALTER TABLE [SablonDersleri] ADD CONSTRAINT [CK_SablonDersi_Akts] CHECK ([Akts] IS NULL OR [Akts] >= 0);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261011084412_SablonaOzelDersBilgisi', N'10.0.16');
GO

DROP INDEX [IX_DersSablonlari_Tur_HedefBolum_KaynakAnaDal] ON [DersSablonlari];
GO

ALTER TABLE [OgrenciProgramlari] ADD [MufredatSablonId] uniqueidentifier NULL;
GO

ALTER TABLE [DersSablonlari] ADD [MufredatNo] int NOT NULL DEFAULT 1;
GO

WITH numbered AS (
    SELECT Id, ROW_NUMBER() OVER (
        PARTITION BY Tur, HedefBolum, KaynakAnaDal
        ORDER BY OlusturulmaAni, Id) AS No
    FROM DersSablonlari
)
UPDATE t SET MufredatNo = n.No
FROM DersSablonlari t JOIN numbered n ON n.Id = t.Id;
GO

CREATE INDEX [IX_OgrenciProgramlari_MufredatSablonId] ON [OgrenciProgramlari] ([MufredatSablonId]);
GO

CREATE UNIQUE INDEX [IX_DersSablonlari_Tur_HedefBolum_KaynakAnaDal_MufredatNo] ON [DersSablonlari] ([Tur], [HedefBolum], [KaynakAnaDal], [MufredatNo]);
GO

ALTER TABLE [DersSablonlari] ADD CONSTRAINT [CK_Sablon_MufredatNo] CHECK ([MufredatNo] >= 1);
GO

ALTER TABLE [OgrenciProgramlari] ADD CONSTRAINT [FK_OgrenciProgramlari_DersSablonlari_MufredatSablonId] FOREIGN KEY ([MufredatSablonId]) REFERENCES [DersSablonlari] ([Id]) ON DELETE NO ACTION;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261011093028_MufredatKimligi', N'10.0.16');
GO

ALTER TABLE [SablonDersleri] ADD [Kredi] decimal(6,2) NULL;
GO

ALTER TABLE [SablonDersleri] ADD CONSTRAINT [CK_SablonDersi_Kredi] CHECK ([Kredi] IS NULL OR [Kredi] >= 0);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261011130256_SablonDersiKredi', N'10.0.16');
GO

ALTER TABLE [DersSablonlari] ADD [MufredatAdi] nvarchar(100) NULL;
GO

CREATE UNIQUE INDEX [IX_DersSablonlari_Tur_HedefBolum_KaynakAnaDal_MufredatAdi] ON [DersSablonlari] ([Tur], [HedefBolum], [KaynakAnaDal], [MufredatAdi]) WHERE [MufredatAdi] IS NOT NULL;
GO

ALTER TABLE [DersSablonlari] ADD CONSTRAINT [CK_Sablon_MufredatAdi_Bicim] CHECK ([MufredatAdi] IS NULL OR (LEN(LTRIM(RTRIM([MufredatAdi]))) > 0 AND DATALENGTH([MufredatAdi]) = DATALENGTH(LTRIM(RTRIM([MufredatAdi])))));
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261012201550_MufredatAdi', N'10.0.16');
GO

ALTER TABLE [Belgeler] ADD [GenelBelgeId] uniqueidentifier NULL;
GO

ALTER TABLE [Belgeler] ADD [Sha256] nvarchar(64) NULL;
GO

ALTER TABLE [Belgeler] ADD [SurumNo] int NULL;
GO

CREATE TABLE [GenelBelgeTanimlari] (
    [Id] uniqueidentifier NOT NULL,
    [Tur] nvarchar(80) NOT NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_GenelBelgeTanimlari] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_GenelBelgeTanimlari_Id_Tur] UNIQUE ([Id], [Tur]),
    CONSTRAINT [CK_GenelBelge_Kategori] CHECK ([Tur] IN (N'Akademik takvim', N'Protokoller', N'Ders kayıt rehberi', N'Kurallar ve yönergeler', N'Ders kayıt formları'))
);
GO

CREATE UNIQUE INDEX [IX_Belgeler_GenelBelgeId_SurumNo] ON [Belgeler] ([GenelBelgeId], [SurumNo]) WHERE [Kapsam] = 1 AND [GenelBelgeId] IS NOT NULL AND [SurumNo] IS NOT NULL;
GO

CREATE INDEX [IX_Belgeler_GenelBelgeId_Tur] ON [Belgeler] ([GenelBelgeId], [Tur]);
GO

ALTER TABLE [Belgeler] ADD CONSTRAINT [CK_Belge_GenelDosyaBoyut] CHECK ([GenelBelgeId] IS NULL OR [ResmiBaglanti] IS NOT NULL OR ([BoyutBayt] IS NOT NULL AND [BoyutBayt] > 0 AND [BoyutBayt] <= 10485760));
GO

ALTER TABLE [Belgeler] ADD CONSTRAINT [CK_Belge_GenelDosyaOzet] CHECK ([GenelBelgeId] IS NULL OR [ResmiBaglanti] IS NOT NULL OR ([Sha256] IS NOT NULL AND DATALENGTH([Sha256]) = 128 AND [Sha256] COLLATE Latin1_General_BIN2 NOT LIKE N'%[^0-9A-F]%'));
GO

ALTER TABLE [Belgeler] ADD CONSTRAINT [CK_Belge_GenelSurum] CHECK (([Kapsam] = 1 AND (([GenelBelgeId] IS NULL AND [SurumNo] IS NULL) OR ([GenelBelgeId] IS NOT NULL AND [SurumNo] IS NOT NULL AND [SurumNo] > 0))) OR ([Kapsam] = 2 AND [GenelBelgeId] IS NULL AND [SurumNo] IS NULL));
GO

ALTER TABLE [Belgeler] ADD CONSTRAINT [FK_Belgeler_GenelBelgeTanimlari_GenelBelgeId_Tur] FOREIGN KEY ([GenelBelgeId], [Tur]) REFERENCES [GenelBelgeTanimlari] ([Id], [Tur]) ON DELETE NO ACTION;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261012232259_GenelBelgeSurum', N'10.0.16');
GO

CREATE TABLE [DersKayitKapilari] (
    [DonemId] uniqueidentifier NOT NULL,
    [AcikMi] bit NOT NULL DEFAULT CAST(0 AS bit),
    [AcilisAniUtc] datetimeoffset NULL,
    [KapanisAniUtc] datetimeoffset NULL,
    [PlanlayanKullaniciId] uniqueidentifier NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DersKayitKapilari] PRIMARY KEY ([DonemId]),
    CONSTRAINT [CK_KayitKapisi_Acilis] CHECK ([AcikMi] = 0 OR [AcilisAniUtc] IS NULL),
    CONSTRAINT [CK_KayitKapisi_Planlayan] CHECK (([AcilisAniUtc] IS NULL AND [KapanisAniUtc] IS NULL) OR [PlanlayanKullaniciId] IS NOT NULL),
    CONSTRAINT [CK_KayitKapisi_Sira] CHECK ([AcilisAniUtc] IS NULL OR [KapanisAniUtc] IS NULL OR [KapanisAniUtc] > [AcilisAniUtc]),
    CONSTRAINT [FK_DersKayitKapilari_Donemler_DonemId] FOREIGN KEY ([DonemId]) REFERENCES [Donemler] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersKayitKapilari_Kullanicilar_PlanlayanKullaniciId] FOREIGN KEY ([PlanlayanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE INDEX [IX_DersKayitKapilari_PlanlayanKullaniciId] ON [DersKayitKapilari] ([PlanlayanKullaniciId]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261012234843_DersKayitKapisi', N'10.0.16');
GO

ALTER TABLE [DersSecimKalemleri] ADD [KrediKopyasi] decimal(6,2) NULL;
GO

ALTER TABLE [DersSecimKalemleri] ADD [MufredatYariyiliKopyasi] int NULL;
GO

ALTER TABLE [DersSecimKalemleri] ADD [TurKopyasi] int NULL;
GO

ALTER TABLE [DersSecimKalemleri] ADD CONSTRAINT [CK_DersKalemi_Kredi] CHECK ([KrediKopyasi] IS NULL OR [KrediKopyasi] >= 0);
GO

ALTER TABLE [DersSecimKalemleri] ADD CONSTRAINT [CK_DersKalemi_Tur] CHECK ([TurKopyasi] IS NULL OR [TurKopyasi] IN (1,2,3));
GO

ALTER TABLE [DersSecimKalemleri] ADD CONSTRAINT [CK_DersKalemi_Yariyil] CHECK ([MufredatYariyiliKopyasi] IS NULL OR [MufredatYariyiliKopyasi] BETWEEN 1 AND 8);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261013002418_DersKalemiSnapshot', N'10.0.16');
GO

ALTER TABLE [DersSecimKalemleri] DROP CONSTRAINT [FK_DersSecimKalemleri_SablonDonemDersleri_SablonId_DonemId_DersId];
GO

ALTER TABLE [SablonDersleri] DROP CONSTRAINT [CK_SablonDersi_Yariyil];
GO

DROP INDEX [IX_DersSecimKalemleri_SablonId_DonemId_DersId] ON [DersSecimKalemleri];
GO

ALTER TABLE [SablonDersleri] ADD CONSTRAINT [CK_SablonDersi_Yariyil] CHECK ([MufredatYariyili] BETWEEN 1 AND 8);
GO

CREATE INDEX [IX_DersSecimKalemleri_SablonId_DersId] ON [DersSecimKalemleri] ([SablonId], [DersId]);
GO

ALTER TABLE [DersSecimKalemleri] ADD CONSTRAINT [FK_DersSecimKalemleri_SablonDersleri_SablonId_DersId] FOREIGN KEY ([SablonId], [DersId]) REFERENCES [SablonDersleri] ([SablonId], [DersId]) ON DELETE NO ACTION;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261013002524_DersKalemiSablonFk', N'10.0.16');
GO

DROP INDEX [IX_GanoKontrolSonuclari_GanoKaydiId_KuralKodu] ON [GanoKontrolSonuclari];
GO

ALTER TABLE [GanoKontrolSonuclari] ADD [GanoKopyasi] decimal(3,2) NULL;
GO

ALTER TABLE [GanoKontrolSonuclari] ADD [RevizyonNo] int NULL;
GO

CREATE UNIQUE INDEX [IX_GanoKontrolSonuclari_GanoKaydiId_KuralKodu_RevizyonNo] ON [GanoKontrolSonuclari] ([GanoKaydiId], [KuralKodu], [RevizyonNo]);
GO

ALTER TABLE [GanoKontrolSonuclari] ADD CONSTRAINT [CK_GanoSonuc_Revizyon] CHECK (([RevizyonNo] IS NULL AND [GanoKopyasi] IS NULL) OR ([RevizyonNo] IS NOT NULL AND [RevizyonNo] >= 1 AND [GanoKopyasi] IS NOT NULL AND [GanoKopyasi] BETWEEN 0 AND 4));
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261013111013_GanoSonucRevizyon', N'10.0.16');
GO

ALTER TABLE [KosulKumeleri] ADD [AkademikKosulSurumuId] uniqueidentifier NULL;
GO

ALTER TABLE [KosulDegerleri] ADD [Aciklama] nvarchar(2000) NULL;
GO

ALTER TABLE [KosulDegerleri] ADD [Amac] int NULL;
GO

ALTER TABLE [KosulDegerleri] ADD [KontrolTuru] int NULL;
GO

ALTER TABLE [KosulDegerleri] ADD [KuralKimligi] uniqueidentifier NULL;
GO

ALTER TABLE [KosulDegerleri] ADD [SiraNo] int NULL;
GO

CREATE TABLE [AkademikKosulSurumleri] (
    [Id] uniqueidentifier NOT NULL,
    [ProgramTuru] int NOT NULL,
    [SurumNo] int NOT NULL,
    [TamamlandiMi] bit NOT NULL,
    [OlusturanKullaniciId] uniqueidentifier NOT NULL,
    [OlusturulmaAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_AkademikKosulSurumleri] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_AkademikKosulSurumleri_Id_ProgramTuru] UNIQUE ([Id], [ProgramTuru]),
    CONSTRAINT [CK_AkademikKosulSurumu_Deger] CHECK ([ProgramTuru] IN (1, 2) AND [SurumNo] >= 1),
    CONSTRAINT [FK_AkademikKosulSurumleri_Kullanicilar_OlusturanKullaniciId] FOREIGN KEY ([OlusturanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE UNIQUE INDEX [IX_KosulKumeleri_AkademikKosulSurumuId_Kapsam] ON [KosulKumeleri] ([AkademikKosulSurumuId], [Kapsam]) WHERE [AkademikKosulSurumuId] IS NOT NULL;
GO

CREATE INDEX [IX_KosulKumeleri_AkademikKosulSurumuId_ProgramTuru] ON [KosulKumeleri] ([AkademikKosulSurumuId], [ProgramTuru]);
GO

CREATE UNIQUE INDEX [IX_KosulDegerleri_KosulKumesiId_KuralKimligi] ON [KosulDegerleri] ([KosulKumesiId], [KuralKimligi]) WHERE [KuralKimligi] IS NOT NULL;
GO

CREATE UNIQUE INDEX [IX_KosulDegerleri_KosulKumesiId_SiraNo] ON [KosulDegerleri] ([KosulKumesiId], [SiraNo]) WHERE [SiraNo] IS NOT NULL;
GO

ALTER TABLE [KosulDegerleri] ADD CONSTRAINT [CK_Kosul_KontrolTuru] CHECK ([KontrolTuru] IS NULL OR ([NormalEsik] IS NOT NULL AND [ReferansDegeri] IS NULL AND [DegerlendirmeTuru] = 1 AND (([KontrolTuru] = 1 AND [AltEsik] IS NULL AND [IzinSayisi] IS NULL AND [IzinTuru] IS NULL AND [ArdisikDonemSayisi] IS NULL) OR ([KontrolTuru] = 2 AND [AltEsik] IS NOT NULL AND [IzinSayisi] IS NOT NULL AND [IzinTuru] IS NOT NULL AND [IzinTuru] = 1 AND [ArdisikDonemSayisi] IS NULL) OR ([KontrolTuru] = 3 AND [AltEsik] IS NULL AND [IzinSayisi] IS NULL AND [IzinTuru] IS NOT NULL AND [IzinTuru] = 2 AND [ArdisikDonemSayisi] IS NOT NULL))));
GO

ALTER TABLE [KosulDegerleri] ADD CONSTRAINT [CK_Kosul_Tanim] CHECK (([KuralKimligi] IS NULL AND [Amac] IS NULL AND [KontrolTuru] IS NULL AND [SiraNo] IS NULL AND [Aciklama] IS NULL) OR ([KuralKimligi] IS NOT NULL AND [KuralKimligi] <> '00000000-0000-0000-0000-000000000000' AND [Amac] IS NOT NULL AND [Amac] IN (1, 2) AND [KontrolTuru] IS NOT NULL AND [KontrolTuru] IN (1, 2, 3) AND [SiraNo] IS NOT NULL AND [SiraNo] >= 1 AND [Aciklama] IS NOT NULL AND LEN(LTRIM(RTRIM([Aciklama]))) > 0 AND [KuralKodu] = REPLACE(CONVERT(nvarchar(36), [KuralKimligi]), '-', '')));
GO

ALTER TABLE [KosulKumeleri] ADD CONSTRAINT [CK_KosulKumesi_SurumKapsam] CHECK ([AkademikKosulSurumuId] IS NULL OR ([ProgramTuru] = 1 AND [Kapsam] IN (1, 2)) OR ([ProgramTuru] = 2 AND [Kapsam] IN (1, 3)));
GO

CREATE INDEX [IX_AkademikKosulSurumleri_OlusturanKullaniciId] ON [AkademikKosulSurumleri] ([OlusturanKullaniciId]);
GO

CREATE UNIQUE INDEX [IX_AkademikKosulSurumleri_ProgramTuru_SurumNo] ON [AkademikKosulSurumleri] ([ProgramTuru], [SurumNo]);
GO

ALTER TABLE [KosulKumeleri] ADD CONSTRAINT [FK_KosulKumeleri_AkademikKosulSurumleri_AkademikKosulSurumuId_ProgramTuru] FOREIGN KEY ([AkademikKosulSurumuId], [ProgramTuru]) REFERENCES [AkademikKosulSurumleri] ([Id], [ProgramTuru]) ON DELETE NO ACTION;
GO

EXEC(N'CREATE TRIGGER [dbo].[TR_AkademikKosulSurumleri_Degismez]
ON [dbo].[AkademikKosulSurumleri] AFTER UPDATE, DELETE AS
BEGIN
  SET NOCOUNT ON; SET XACT_ABORT OFF;
  IF EXISTS (SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.Id=d.Id
    WHERE i.Id IS NULL OR d.TamamlandiMi=1 OR i.TamamlandiMi=0
    OR d.ProgramTuru<>i.ProgramTuru OR d.SurumNo<>i.SurumNo
    OR d.OlusturanKullaniciId<>i.OlusturanKullaniciId OR d.OlusturulmaAni<>i.OlusturulmaAni)
    THROW 51001,N''Koşul sürümü değişmez; yalnız ilk tamamlanma geçişi izinlidir.'',1;
END');
GO

EXEC(N'CREATE TRIGGER [dbo].[TR_KosulKumeleri_SurumKoruma]
ON [dbo].[KosulKumeleri] AFTER INSERT, UPDATE, DELETE AS
BEGIN
  SET NOCOUNT ON; SET XACT_ABORT OFF;
  IF EXISTS (SELECT 1 FROM deleted d WHERE d.AkademikKosulSurumuId IS NOT NULL
    OR EXISTS(SELECT 1 FROM dbo.GanoKontrolSonuclari r WHERE r.KosulKumesiId=d.Id))
    THROW 51001,N''Kullanılmış veya sürümlü koşul kümesi değişmez.'',1;
  IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.AkademikKosulSurumleri v ON v.Id=i.AkademikKosulSurumuId
    WHERE v.TamamlandiMi=1 OR EXISTS(SELECT 1 FROM deleted d WHERE d.Id=i.Id))
    THROW 51001,N''Tamamlanmış sürüme koşul eklenemez veya eski küme atanamaz.'',1;
END');
GO

EXEC(N'CREATE TRIGGER [dbo].[TR_KosulDegerleri_SurumKoruma]
ON [dbo].[KosulDegerleri] AFTER INSERT, UPDATE, DELETE AS
BEGIN
  SET NOCOUNT ON; SET XACT_ABORT OFF;
  IF EXISTS (SELECT 1 FROM deleted d JOIN dbo.KosulKumeleri k ON k.Id=d.KosulKumesiId
    WHERE k.AkademikKosulSurumuId IS NOT NULL
    OR EXISTS(SELECT 1 FROM dbo.GanoKontrolSonuclari r WHERE r.KosulKumesiId=d.KosulKumesiId AND r.KuralKodu=d.KuralKodu))
    THROW 51001,N''Kullanılmış veya sürümlü kural değişmez.'',1;
  IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.KosulKumeleri k ON k.Id=i.KosulKumesiId
    LEFT JOIN dbo.AkademikKosulSurumleri v ON v.Id=k.AkademikKosulSurumuId
    WHERE v.TamamlandiMi=1 OR (k.AkademikKosulSurumuId IS NULL AND i.KuralKimligi IS NOT NULL)
    OR (k.AkademikKosulSurumuId IS NOT NULL AND i.KuralKimligi IS NULL)
    OR EXISTS(SELECT 1 FROM dbo.GanoKontrolSonuclari r WHERE r.KosulKumesiId=k.Id))
    THROW 51001,N''Tamamlanmış sürüme kural eklenemez; eski kuralın tanımı tahminle doldurulamaz.'',1;
END');
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261013121237_AkademikKosulSurumu', N'10.0.16');
GO

CREATE TABLE [PersonelGorusmeBilgileri] (
    [KullaniciId] uniqueidentifier NOT NULL,
    [Blok] nvarchar(80) NOT NULL,
    [Oda] nvarchar(80) NOT NULL,
    [AraliklarJson] nvarchar(4000) NOT NULL,
    [DegisiklikAni] datetimeoffset NOT NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_PersonelGorusmeBilgileri] PRIMARY KEY ([KullaniciId]),
    CONSTRAINT [CK_Gorusme_Json] CHECK (ISJSON([AraliklarJson]) = 1),
    CONSTRAINT [FK_PersonelGorusmeBilgileri_Kullanicilar_KullaniciId] FOREIGN KEY ([KullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261013231142_PersonelGorusmeBilgisi', N'10.0.16');
GO

ALTER TABLE [SohbetMesajlari] ADD [KaldirmaAni] datetimeoffset NULL;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261014075527_SohbetMesajKaldirma', N'10.0.16');
GO

ALTER TABLE [SohbetMesajlari] ADD [SabitlendiMi] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

CREATE TABLE [SohbetTemizlikDurumlari] (
    [Id] int NOT NULL,
    [SonIslenenDonem] int NOT NULL,
    [SonCalismaAni] datetimeoffset NULL,
    CONSTRAINT [PK_SohbetTemizlikDurumlari] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_SohbetTemizlik_Tek] CHECK ([Id] = 1)
);
GO

INSERT INTO [SohbetTemizlikDurumlari] ([Id],[SonIslenenDonem],[SonCalismaAni]) SELECT 1,YEAR(SYSDATETIMEOFFSET() AT TIME ZONE 'Turkey Standard Time')*100+MONTH(SYSDATETIMEOFFSET() AT TIME ZONE 'Turkey Standard Time'),NULL;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261014080230_SohbetAylikTemizlik', N'10.0.16');
GO

ALTER TABLE [OgrenciProgramlari] ADD [KabulAkademikYilBaslangici] int NULL;
GO

ALTER TABLE [OgrenciProgramlari] ADD [KabulYariyili] int NULL;
GO

ALTER TABLE [OgrenciProgramlari] ADD [KararAni] datetimeoffset NULL;
GO

ALTER TABLE [OgrenciProgramlari] ADD [KararGerekcesi] nvarchar(2000) NULL;
GO

ALTER TABLE [OgrenciProgramlari] ADD [KararVerenKullaniciId] uniqueidentifier NULL;
GO

ALTER TABLE [OgrenciProgramlari] ADD [RowVersion] rowversion NOT NULL;
GO

ALTER TABLE [OgrenciProgramlari] ADD [SonKarar] int NULL;
GO

CREATE INDEX [IX_OgrenciProgramlari_KararVerenKullaniciId] ON [OgrenciProgramlari] ([KararVerenKullaniciId]);
GO

ALTER TABLE [OgrenciProgramlari] ADD CONSTRAINT [CK_Program_KabulDonemi] CHECK (([KabulAkademikYilBaslangici] IS NULL AND [KabulYariyili] IS NULL) OR ([KabulAkademikYilBaslangici] IS NOT NULL AND [KabulYariyili] IS NOT NULL AND [KabulAkademikYilBaslangici] BETWEEN 1 AND 9998 AND [KabulYariyili] IN (1,2)));
GO

ALTER TABLE [OgrenciProgramlari] ADD CONSTRAINT [CK_Program_Karar] CHECK (([SonKarar] IS NULL AND [KararGerekcesi] IS NULL AND [KararVerenKullaniciId] IS NULL AND [KararAni] IS NULL) OR ([SonKarar] IS NOT NULL AND [SonKarar] IN (1,2,3) AND [AktifMi] = 0 AND [KararGerekcesi] IS NOT NULL AND LEN(LTRIM(RTRIM([KararGerekcesi]))) > 0 AND [KararVerenKullaniciId] IS NOT NULL AND [KararAni] IS NOT NULL AND (([SonKarar] = 1 AND [Tur] = 1) OR ([SonKarar] = 2 AND [Tur] = 2) OR [SonKarar] = 3)));
GO

ALTER TABLE [OgrenciProgramlari] ADD CONSTRAINT [FK_OgrenciProgramlari_Kullanicilar_KararVerenKullaniciId] FOREIGN KEY ([KararVerenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION;
GO

EXEC(N'CREATE TRIGGER [dbo].[TR_DegisiklikGecmisi_Degismez]
ON [dbo].[DegisiklikGecmisi] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted)
        THROW 51001, N''İşlem geçmişi değiştirilemez veya silinemez.'', 1;
END');
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261014195255_HocaKabulDonemiVeManuelKarar', N'10.0.16');
GO

ALTER TABLE [DersSecimleri] DROP CONSTRAINT [CK_DersSecimi_Onay];
GO

DROP INDEX [IX_DersSecimKalemleri_ListeId_DersId] ON [DersSecimKalemleri];
GO

DROP INDEX [IX_Belgeler_DersSecimiId_ProgramId] ON [Belgeler];
GO

DROP INDEX [IX_Belgeler_EvrakGonderimiId_ProgramId] ON [Belgeler];
GO

ALTER TABLE [GanoKontrolSonuclari] ADD [KaynakKopyasi] nvarchar(500) NULL;
GO

ALTER TABLE [GanoKontrolKayitlari] ADD [Kaynak] nvarchar(500) NULL;
GO

ALTER TABLE [DersSecimleri] ADD [GecmisAktarimiMi] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [DersSecimleri] ADD [KararGerekcesi] nvarchar(2000) NULL;
GO

ALTER TABLE [DersSecimleri] ADD [OgrenciKilidi] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [DersSecimKalemleri] ADD [DuzeltmeGerekcesi] nvarchar(2000) NULL;
GO

ALTER TABLE [DersSecimKalemleri] ADD [IptalAni] datetimeoffset NULL;
GO

ALTER TABLE [DersSecimKalemleri] ADD [IptalEdenKullaniciId] uniqueidentifier NULL;
GO

ALTER TABLE [DersSecimKalemleri] ADD [IptalGerekcesi] nvarchar(2000) NULL;
GO

ALTER TABLE [Belgeler] ADD [ArsivDonemId] uniqueidentifier NULL;
GO

ALTER TABLE [Belgeler] ADD [EkBelgeIstegiId] uniqueidentifier NULL;
GO

ALTER TABLE [Belgeler] ADD [KararAni] datetimeoffset NULL;
GO

ALTER TABLE [Belgeler] ADD [KararGerekcesi] nvarchar(2000) NULL;
GO

ALTER TABLE [Belgeler] ADD [KararVerenKullaniciId] uniqueidentifier NULL;
GO

ALTER TABLE [Belgeler] ADD [KisiselBelgeSerisiId] uniqueidentifier NULL;
GO

ALTER TABLE [Belgeler] ADD [KisiselSurumNo] int NULL;
GO

ALTER TABLE [Belgeler] ADD [KisiselTur] int NULL;
GO

ALTER TABLE [Belgeler] ADD [OnayDurumu] int NULL;
GO

ALTER TABLE [EvrakGonderimleri] ADD CONSTRAINT [AK_EvrakGonderimleri_Id_ProgramId_DonemId] UNIQUE ([Id], [ProgramId], [DonemId]);
GO

ALTER TABLE [DersSecimleri] ADD CONSTRAINT [AK_DersSecimleri_Id_ProgramId_DonemId] UNIQUE ([Id], [ProgramId], [DonemId]);
GO

ALTER TABLE [DersSecimKalemleri] ADD CONSTRAINT [AK_DersSecimKalemleri_Id_ProgramId_DonemId] UNIQUE ([Id], [ProgramId], [DonemId]);
GO

CREATE TABLE [DersDenemeleri] (
    [Id] uniqueidentifier NOT NULL,
    [ProgramId] uniqueidentifier NOT NULL,
    [DonemId] uniqueidentifier NOT NULL,
    [DersSecimKalemiId] uniqueidentifier NOT NULL,
    [Kaynak] int NOT NULL,
    [OlusturanKullaniciId] uniqueidentifier NOT NULL,
    [OlusturmaAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_DersDenemeleri] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_DersDenemesi_Kaynak] CHECK ([Kaynak] IN (1,2,3)),
    CONSTRAINT [FK_DersDenemeleri_DersSecimKalemleri_DersSecimKalemiId_ProgramId_DonemId] FOREIGN KEY ([DersSecimKalemiId], [ProgramId], [DonemId]) REFERENCES [DersSecimKalemleri] ([Id], [ProgramId], [DonemId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersDenemeleri_Kullanicilar_OlusturanKullaniciId] FOREIGN KEY ([OlusturanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [DersListeSurumleri] (
    [Id] uniqueidentifier NOT NULL,
    [ListeId] uniqueidentifier NOT NULL,
    [SurumNo] int NOT NULL,
    [Durum] int NOT NULL,
    [Gerekce] nvarchar(2000) NULL,
    [KopyaJson] nvarchar(max) NOT NULL,
    [EskiKayitKopyasi] bit NOT NULL,
    [YapanKullaniciId] uniqueidentifier NOT NULL,
    [IslemAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_DersListeSurumleri] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_DersListeSurumu] CHECK ([SurumNo] > 0 AND [Durum] IN (1,2,3,4) AND ISJSON([KopyaJson]) = 1),
    CONSTRAINT [FK_DersListeSurumleri_DersSecimleri_ListeId] FOREIGN KEY ([ListeId]) REFERENCES [DersSecimleri] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersListeSurumleri_Kullanicilar_YapanKullaniciId] FOREIGN KEY ([YapanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [EkBelgeIstekleri] (
    [Id] uniqueidentifier NOT NULL,
    [ProgramId] uniqueidentifier NOT NULL,
    [DonemId] uniqueidentifier NOT NULL,
    [BelgeTuru] int NOT NULL,
    [IstekMetni] nvarchar(2000) NOT NULL,
    [IsteyenKullaniciId] uniqueidentifier NOT NULL,
    [IstekAni] datetimeoffset NOT NULL,
    [Durum] int NOT NULL,
    [KararVerenKullaniciId] uniqueidentifier NULL,
    [KararAni] datetimeoffset NULL,
    [KararGerekcesi] nvarchar(2000) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_EkBelgeIstekleri] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_EkBelgeIstekleri_Id_ProgramId_DonemId_BelgeTuru] UNIQUE ([Id], [ProgramId], [DonemId], [BelgeTuru]),
    CONSTRAINT [CK_EkBelgeIstegi_Karar] CHECK (([Durum] IN (1,2) AND [KararAni] IS NULL AND [KararVerenKullaniciId] IS NULL AND [KararGerekcesi] IS NULL) OR ([Durum] = 3 AND [KararAni] IS NOT NULL AND [KararVerenKullaniciId] IS NOT NULL) OR ([Durum] IN (4,5) AND [KararAni] IS NOT NULL AND [KararVerenKullaniciId] IS NOT NULL AND [KararGerekcesi] IS NOT NULL AND LEN(LTRIM(RTRIM([KararGerekcesi]))) > 0)),
    CONSTRAINT [CK_EkBelgeIstegi_TurDurum] CHECK ([BelgeTuru] IN (1,2,3,4,5) AND [Durum] IN (1,2,3,4,5) AND LEN(LTRIM(RTRIM([IstekMetni]))) > 0),
    CONSTRAINT [FK_EkBelgeIstekleri_Donemler_DonemId] FOREIGN KEY ([DonemId]) REFERENCES [Donemler] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_EkBelgeIstekleri_Kullanicilar_IsteyenKullaniciId] FOREIGN KEY ([IsteyenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_EkBelgeIstekleri_Kullanicilar_KararVerenKullaniciId] FOREIGN KEY ([KararVerenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_EkBelgeIstekleri_OgrenciProgramlari_ProgramId] FOREIGN KEY ([ProgramId]) REFERENCES [OgrenciProgramlari] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [KisiselBelgeSerileri] (
    [Id] uniqueidentifier NOT NULL,
    [ProgramId] uniqueidentifier NOT NULL,
    [DonemId] uniqueidentifier NOT NULL,
    [Tur] int NOT NULL,
    [OgrenciKilidi] bit NOT NULL,
    [OlusturanKullaniciId] uniqueidentifier NOT NULL,
    [OlusturulmaAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_KisiselBelgeSerileri] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_KisiselBelgeSerileri_Id_ProgramId_DonemId_Tur] UNIQUE ([Id], [ProgramId], [DonemId], [Tur]),
    CONSTRAINT [CK_KisiselBelgeSerisi_Tur] CHECK ([Tur] IN (1,2,3,4,5)),
    CONSTRAINT [FK_KisiselBelgeSerileri_Donemler_DonemId] FOREIGN KEY ([DonemId]) REFERENCES [Donemler] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_KisiselBelgeSerileri_Kullanicilar_OlusturanKullaniciId] FOREIGN KEY ([OlusturanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_KisiselBelgeSerileri_OgrenciProgramlari_ProgramId] FOREIGN KEY ([ProgramId]) REFERENCES [OgrenciProgramlari] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [SohbetMesajEkleri] (
    [Id] uniqueidentifier NOT NULL,
    [SohbetMesajiId] uniqueidentifier NOT NULL,
    [DosyaAdi] nvarchar(250) NOT NULL,
    [DepolamaAnahtari] nvarchar(40) NOT NULL,
    [IcerikTuru] nvarchar(120) NOT NULL,
    [BoyutBayt] bigint NOT NULL,
    [Sha256] nvarchar(64) NOT NULL,
    [YuklemeAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_SohbetMesajEkleri] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_SohbetMesajEki_Boyut] CHECK ([BoyutBayt] BETWEEN 1 AND 10485760),
    CONSTRAINT [FK_SohbetMesajEkleri_SohbetMesajlari_SohbetMesajiId] FOREIGN KEY ([SohbetMesajiId]) REFERENCES [SohbetMesajlari] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [DersDenemeSurumleri] (
    [Id] uniqueidentifier NOT NULL,
    [DenemeId] uniqueidentifier NOT NULL,
    [SurumNo] int NOT NULL,
    [Durum] int NOT NULL,
    [Not] nvarchar(32) NULL,
    [GecilenDonemId] uniqueidentifier NULL,
    [OnayDurumu] int NOT NULL,
    [Gerekce] nvarchar(2000) NULL,
    [YapanKullaniciId] uniqueidentifier NOT NULL,
    [IslemAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_DersDenemeSurumleri] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_DersDenemeSurumu_Durum] CHECK ([SurumNo] > 0 AND [Durum] IN (1,2,3,4,5,6) AND [OnayDurumu] IN (1,2,3,4)),
    CONSTRAINT [CK_DersDenemeSurumu_GecilenDonem] CHECK (([Durum] = 3 AND [GecilenDonemId] IS NOT NULL) OR ([Durum] <> 3 AND [GecilenDonemId] IS NULL)),
    CONSTRAINT [CK_DersDenemeSurumu_Gerekce] CHECK ([OnayDurumu] NOT IN (3,4) OR ([Gerekce] IS NOT NULL AND LEN(LTRIM(RTRIM([Gerekce]))) > 0)),
    CONSTRAINT [FK_DersDenemeSurumleri_DersDenemeleri_DenemeId] FOREIGN KEY ([DenemeId]) REFERENCES [DersDenemeleri] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersDenemeSurumleri_Donemler_GecilenDonemId] FOREIGN KEY ([GecilenDonemId]) REFERENCES [Donemler] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersDenemeSurumleri_Kullanicilar_YapanKullaniciId] FOREIGN KEY ([YapanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

ALTER TABLE [DersSecimleri] ADD CONSTRAINT [CK_DersSecimi_Onay] CHECK (([Durum] = 1 AND [OnaylayanKullaniciId] IS NULL AND [OnayAni] IS NULL AND [KararGerekcesi] IS NULL) OR ([Durum] = 2 AND [OnaylayanKullaniciId] IS NOT NULL AND [OnayAni] IS NOT NULL) OR ([Durum] IN (3,4) AND [OnaylayanKullaniciId] IS NOT NULL AND [OnayAni] IS NOT NULL AND [KararGerekcesi] IS NOT NULL AND LEN(LTRIM(RTRIM([KararGerekcesi]))) > 0));
GO

CREATE INDEX [IX_DersSecimKalemleri_IptalEdenKullaniciId] ON [DersSecimKalemleri] ([IptalEdenKullaniciId]);
GO

CREATE UNIQUE INDEX [IX_DersSecimKalemleri_ListeId_DersId] ON [DersSecimKalemleri] ([ListeId], [DersId]) WHERE [IptalAni] IS NULL;
GO

ALTER TABLE [DersSecimKalemleri] ADD CONSTRAINT [CK_DersKalemi_Iptal] CHECK (([IptalAni] IS NULL AND [IptalEdenKullaniciId] IS NULL AND [IptalGerekcesi] IS NULL) OR ([IptalAni] IS NOT NULL AND [IptalEdenKullaniciId] IS NOT NULL AND [IptalGerekcesi] IS NOT NULL AND LEN(LTRIM(RTRIM([IptalGerekcesi]))) > 0));
GO

CREATE INDEX [IX_Belgeler_DersSecimiId_ProgramId_ArsivDonemId] ON [Belgeler] ([DersSecimiId], [ProgramId], [ArsivDonemId]);
GO

CREATE INDEX [IX_Belgeler_EkBelgeIstegiId_ProgramId_ArsivDonemId_KisiselTur] ON [Belgeler] ([EkBelgeIstegiId], [ProgramId], [ArsivDonemId], [KisiselTur]);
GO

CREATE INDEX [IX_Belgeler_EvrakGonderimiId_ProgramId_ArsivDonemId] ON [Belgeler] ([EvrakGonderimiId], [ProgramId], [ArsivDonemId]);
GO

CREATE INDEX [IX_Belgeler_KararVerenKullaniciId] ON [Belgeler] ([KararVerenKullaniciId]);
GO

CREATE UNIQUE INDEX [IX_Belgeler_KisiselBelgeSerisiId_KisiselSurumNo] ON [Belgeler] ([KisiselBelgeSerisiId], [KisiselSurumNo]) WHERE [KisiselBelgeSerisiId] IS NOT NULL;
GO

CREATE INDEX [IX_Belgeler_KisiselBelgeSerisiId_ProgramId_ArsivDonemId_KisiselTur] ON [Belgeler] ([KisiselBelgeSerisiId], [ProgramId], [ArsivDonemId], [KisiselTur]);
GO

ALTER TABLE [Belgeler] ADD CONSTRAINT [CK_Belge_ArsivSerisi] CHECK (([KisiselBelgeSerisiId] IS NULL AND [KisiselSurumNo] IS NULL AND [KisiselTur] IS NULL AND [ArsivDonemId] IS NULL AND [EkBelgeIstegiId] IS NULL) OR ([Kapsam] = 2 AND [KisiselBelgeSerisiId] IS NOT NULL AND [KisiselSurumNo] IS NOT NULL AND [KisiselSurumNo] > 0 AND [KisiselTur] IS NOT NULL AND [KisiselTur] IN (1,2,3,4,5) AND [ArsivDonemId] IS NOT NULL AND [ProgramId] IS NOT NULL AND [OnayDurumu] IS NOT NULL));
GO

ALTER TABLE [Belgeler] ADD CONSTRAINT [CK_Belge_OnayKarari] CHECK (([OnayDurumu] IS NULL AND [KararAni] IS NULL AND [KararVerenKullaniciId] IS NULL AND [KararGerekcesi] IS NULL) OR ([Kapsam] = 2 AND [OnayDurumu] IS NOT NULL AND (([OnayDurumu] = 1 AND [KararAni] IS NULL AND [KararVerenKullaniciId] IS NULL AND [KararGerekcesi] IS NULL) OR ([OnayDurumu] = 2 AND [KararAni] IS NOT NULL AND [KararVerenKullaniciId] IS NOT NULL) OR ([OnayDurumu] IN (3,4) AND [KararAni] IS NOT NULL AND [KararVerenKullaniciId] IS NOT NULL AND [KararGerekcesi] IS NOT NULL AND LEN(LTRIM(RTRIM([KararGerekcesi]))) > 0))));
GO

CREATE UNIQUE INDEX [IX_DersDenemeleri_DersSecimKalemiId] ON [DersDenemeleri] ([DersSecimKalemiId]);
GO

CREATE INDEX [IX_DersDenemeleri_DersSecimKalemiId_ProgramId_DonemId] ON [DersDenemeleri] ([DersSecimKalemiId], [ProgramId], [DonemId]);
GO

CREATE INDEX [IX_DersDenemeleri_OlusturanKullaniciId] ON [DersDenemeleri] ([OlusturanKullaniciId]);
GO

CREATE INDEX [IX_DersDenemeleri_ProgramId_DonemId] ON [DersDenemeleri] ([ProgramId], [DonemId]);
GO

CREATE UNIQUE INDEX [IX_DersDenemeSurumleri_DenemeId_SurumNo] ON [DersDenemeSurumleri] ([DenemeId], [SurumNo]);
GO

CREATE INDEX [IX_DersDenemeSurumleri_GecilenDonemId] ON [DersDenemeSurumleri] ([GecilenDonemId]);
GO

CREATE INDEX [IX_DersDenemeSurumleri_YapanKullaniciId] ON [DersDenemeSurumleri] ([YapanKullaniciId]);
GO

CREATE UNIQUE INDEX [IX_DersListeSurumleri_ListeId_SurumNo] ON [DersListeSurumleri] ([ListeId], [SurumNo]);
GO

CREATE INDEX [IX_DersListeSurumleri_YapanKullaniciId] ON [DersListeSurumleri] ([YapanKullaniciId]);
GO

CREATE INDEX [IX_EkBelgeIstekleri_DonemId] ON [EkBelgeIstekleri] ([DonemId]);
GO

CREATE INDEX [IX_EkBelgeIstekleri_IsteyenKullaniciId] ON [EkBelgeIstekleri] ([IsteyenKullaniciId]);
GO

CREATE INDEX [IX_EkBelgeIstekleri_KararVerenKullaniciId] ON [EkBelgeIstekleri] ([KararVerenKullaniciId]);
GO

CREATE INDEX [IX_EkBelgeIstekleri_ProgramId_DonemId_Durum] ON [EkBelgeIstekleri] ([ProgramId], [DonemId], [Durum]);
GO

CREATE INDEX [IX_KisiselBelgeSerileri_DonemId] ON [KisiselBelgeSerileri] ([DonemId]);
GO

CREATE INDEX [IX_KisiselBelgeSerileri_OlusturanKullaniciId] ON [KisiselBelgeSerileri] ([OlusturanKullaniciId]);
GO

CREATE INDEX [IX_KisiselBelgeSerileri_ProgramId] ON [KisiselBelgeSerileri] ([ProgramId]);
GO

CREATE UNIQUE INDEX [IX_SohbetMesajEkleri_SohbetMesajiId] ON [SohbetMesajEkleri] ([SohbetMesajiId]);
GO

ALTER TABLE [Belgeler] ADD CONSTRAINT [FK_Belgeler_DersSecimleri_DersSecimiId_ProgramId_ArsivDonemId] FOREIGN KEY ([DersSecimiId], [ProgramId], [ArsivDonemId]) REFERENCES [DersSecimleri] ([Id], [ProgramId], [DonemId]) ON DELETE NO ACTION;
GO

ALTER TABLE [Belgeler] ADD CONSTRAINT [FK_Belgeler_EkBelgeIstekleri_EkBelgeIstegiId_ProgramId_ArsivDonemId_KisiselTur] FOREIGN KEY ([EkBelgeIstegiId], [ProgramId], [ArsivDonemId], [KisiselTur]) REFERENCES [EkBelgeIstekleri] ([Id], [ProgramId], [DonemId], [BelgeTuru]) ON DELETE NO ACTION;
GO

ALTER TABLE [Belgeler] ADD CONSTRAINT [FK_Belgeler_EvrakGonderimleri_EvrakGonderimiId_ProgramId_ArsivDonemId] FOREIGN KEY ([EvrakGonderimiId], [ProgramId], [ArsivDonemId]) REFERENCES [EvrakGonderimleri] ([Id], [ProgramId], [DonemId]) ON DELETE NO ACTION;
GO

ALTER TABLE [Belgeler] ADD CONSTRAINT [FK_Belgeler_KisiselBelgeSerileri_KisiselBelgeSerisiId_ProgramId_ArsivDonemId_KisiselTur] FOREIGN KEY ([KisiselBelgeSerisiId], [ProgramId], [ArsivDonemId], [KisiselTur]) REFERENCES [KisiselBelgeSerileri] ([Id], [ProgramId], [DonemId], [Tur]) ON DELETE NO ACTION;
GO

ALTER TABLE [Belgeler] ADD CONSTRAINT [FK_Belgeler_Kullanicilar_KararVerenKullaniciId] FOREIGN KEY ([KararVerenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION;
GO

ALTER TABLE [DersSecimKalemleri] ADD CONSTRAINT [FK_DersSecimKalemleri_Kullanicilar_IptalEdenKullaniciId] FOREIGN KEY ([IptalEdenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261015080926_HocaDersBelgeArsivVeBildirim', N'10.0.16');
GO

DECLARE @var2 nvarchar(max);
SELECT @var2 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[DegisiklikGecmisi]') AND [c].[name] = N'YapanKullaniciId');
IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [DegisiklikGecmisi] DROP CONSTRAINT ' + @var2 + ';');
ALTER TABLE [DegisiklikGecmisi] ALTER COLUMN [YapanKullaniciId] uniqueidentifier NULL;
GO

ALTER TABLE [DegisiklikGecmisi] ADD CONSTRAINT [CK_Denetim_Aktor] CHECK ([YapanKullaniciId] IS NOT NULL OR ([VarlikTuru] = N'GuvenlikTalebi' AND [Islem] IN (N'GirisTalebi', N'ParolaSifirlamaTalebi')));
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261015165631_AnonimGuvenlikTalebiDenetimi', N'10.0.16');
GO

ALTER TABLE [AkademikKosulSurumleri] ADD [SayisalKurallarJson] nvarchar(max) NOT NULL DEFAULT N'[]';
GO

ALTER TABLE [AkademikKosulSurumleri] ADD CONSTRAINT [CK_AkademikKosulSurumu_SayisalJson] CHECK (ISJSON([SayisalKurallarJson]) = 1 AND LEFT(LTRIM([SayisalKurallarJson]), 1) = N'[');
GO

CREATE OR ALTER TRIGGER [dbo].[TR_AkademikKosulSurumleri_Degismez]
ON [dbo].[AkademikKosulSurumleri] AFTER UPDATE, DELETE AS
BEGIN
  SET NOCOUNT ON; SET XACT_ABORT OFF;
  IF EXISTS (SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.Id=d.Id
    WHERE i.Id IS NULL OR d.TamamlandiMi=1 OR i.TamamlandiMi=0
    OR d.ProgramTuru<>i.ProgramTuru OR d.SurumNo<>i.SurumNo
    OR d.OlusturanKullaniciId<>i.OlusturanKullaniciId OR d.OlusturulmaAni<>i.OlusturulmaAni
    OR d.SayisalKurallarJson<>i.SayisalKurallarJson)
    THROW 51001,N'Koşul sürümü değişmez; yalnız ilk tamamlanma geçişi izinlidir.',1;
END
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261015175006_SayisalAkademikKosullar', N'10.0.16');
GO

ALTER TABLE [Belgeler] ADD [GenelArsivdeMi] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [Belgeler] ADD CONSTRAINT [CK_Belge_GenelArsiv] CHECK ([GenelArsivdeMi] = 0 OR ([Kapsam] = 1 AND [GenelBelgeId] IS NOT NULL));
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261019104915_GenelBelgeKaliciArsiv', N'10.0.16');
GO

CREATE TABLE [ProgramDonemIzinleri] (
    [Id] uniqueidentifier NOT NULL,
    [ProgramId] uniqueidentifier NOT NULL,
    [Baslangic] int NOT NULL,
    [Bitis] int NOT NULL,
    [Tur] nvarchar(16) NOT NULL,
    [Gerekce] nvarchar(2000) NOT NULL,
    [BelgeId] uniqueidentifier NULL,
    [KaydedenId] uniqueidentifier NOT NULL,
    [KayitAni] datetimeoffset NOT NULL,
    [IptalGerekcesi] nvarchar(2000) NULL,
    [IptalEdenId] uniqueidentifier NULL,
    [IptalAni] datetimeoffset NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_ProgramDonemIzinleri] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_DonemIzni_Aralik] CHECK ([Baslangic] BETWEEN 2 AND 19997 AND [Bitis] BETWEEN [Baslangic] AND 19997),
    CONSTRAINT [CK_DonemIzni_Iptal] CHECK (([IptalAni] IS NULL AND [IptalEdenId] IS NULL AND [IptalGerekcesi] IS NULL) OR ([IptalAni] IS NOT NULL AND [IptalEdenId] IS NOT NULL AND LEN(LTRIM(RTRIM([IptalGerekcesi]))) > 0 AND [IptalGerekcesi] IS NOT NULL)),
    CONSTRAINT [CK_DonemIzni_Tur] CHECK ([Tur] IN (N'Izin', N'Dondurma') AND LEN(LTRIM(RTRIM([Gerekce]))) > 0),
    CONSTRAINT [FK_ProgramDonemIzinleri_Belgeler_BelgeId] FOREIGN KEY ([BelgeId]) REFERENCES [Belgeler] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProgramDonemIzinleri_Kullanicilar_IptalEdenId] FOREIGN KEY ([IptalEdenId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProgramDonemIzinleri_Kullanicilar_KaydedenId] FOREIGN KEY ([KaydedenId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProgramDonemIzinleri_OgrenciProgramlari_ProgramId] FOREIGN KEY ([ProgramId]) REFERENCES [OgrenciProgramlari] ([Id]) ON DELETE NO ACTION
);
GO

CREATE INDEX [IX_ProgramDonemIzinleri_BelgeId] ON [ProgramDonemIzinleri] ([BelgeId]);
GO

CREATE INDEX [IX_ProgramDonemIzinleri_IptalEdenId] ON [ProgramDonemIzinleri] ([IptalEdenId]);
GO

CREATE INDEX [IX_ProgramDonemIzinleri_KaydedenId] ON [ProgramDonemIzinleri] ([KaydedenId]);
GO

CREATE INDEX [IX_ProgramDonemIzinleri_ProgramId_Baslangic_Bitis] ON [ProgramDonemIzinleri] ([ProgramId], [Baslangic], [Bitis]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261019204545_ProgramDonemIzni', N'10.0.16');
GO

CREATE TRIGGER TR_ProgramDonemIzinleri_Koru ON ProgramDonemIzinleri AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.Id=d.Id WHERE i.Id IS NULL)
        THROW 51031,N'İzin geçmişi fiziksel silinemez.',1;
    IF EXISTS (SELECT 1 FROM deleted WHERE IptalAni IS NOT NULL)
        THROW 51032,N'İptal edilmiş izin geçmişi değiştirilemez.',1;
    IF UPDATE(ProgramId) OR UPDATE(Baslangic) OR UPDATE(Bitis) OR UPDATE(Tur) OR UPDATE(Gerekce)
        OR UPDATE(BelgeId) OR UPDATE(KaydedenId) OR UPDATE(KayitAni)
        THROW 51033,N'İzin aralığı ve dayanağı korunur; gerekçeli iptal ve yeni kayıt kullanın.',1;
END
GO

ALTER TABLE [KosulDegerleri] DROP CONSTRAINT [CK_Kosul_KontrolTuru];
GO

ALTER TABLE [KosulDegerleri] ADD CONSTRAINT [CK_Kosul_KontrolTuru] CHECK ([KontrolTuru] IS NULL OR ([NormalEsik] IS NOT NULL AND [ReferansDegeri] IS NULL AND [DegerlendirmeTuru] = 1 AND (([KontrolTuru] = 1 AND [AltEsik] IS NULL AND [IzinSayisi] IS NULL AND [IzinTuru] IS NULL AND [ArdisikDonemSayisi] IS NULL) OR ([KontrolTuru] = 2 AND [IzinSayisi] IS NOT NULL AND [IzinTuru] IS NOT NULL AND [IzinTuru] = 1 AND [ArdisikDonemSayisi] IS NULL) OR ([KontrolTuru] = 3 AND [AltEsik] IS NULL AND [IzinSayisi] IS NULL AND [IzinTuru] IS NOT NULL AND [IzinTuru] = 2 AND [ArdisikDonemSayisi] IS NOT NULL))));
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261020065828_EsnekAltSinirVeIzinKoruma', N'10.0.16');
GO

ALTER TABLE [DersSecimKalemleri] ADD CONSTRAINT [AK_DersSecimKalemleri_Id_ListeId] UNIQUE ([Id], [ListeId]);
GO

CREATE TABLE [DersDuzeltmeTalepleri] (
    [Id] uniqueidentifier NOT NULL,
    [ListeId] uniqueidentifier NOT NULL,
    [KalemId] uniqueidentifier NOT NULL,
    [IsteyenKullaniciId] uniqueidentifier NOT NULL,
    [IstekAni] datetimeoffset NOT NULL,
    [Gerekce] nvarchar(2000) NOT NULL,
    [KapatanKullaniciId] uniqueidentifier NULL,
    [KapatilmaAni] datetimeoffset NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DersDuzeltmeTalepleri] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_DersDuzeltme_Gerekce] CHECK (LEN(LTRIM(RTRIM([Gerekce])))>0),
    CONSTRAINT [CK_DersDuzeltme_Kapanis] CHECK (([KapatanKullaniciId] IS NULL AND [KapatilmaAni] IS NULL) OR ([KapatanKullaniciId] IS NOT NULL AND [KapatilmaAni] IS NOT NULL AND [KapatilmaAni]>=[IstekAni])),
    CONSTRAINT [FK_DersDuzeltmeTalepleri_DersSecimKalemleri_KalemId_ListeId] FOREIGN KEY ([KalemId], [ListeId]) REFERENCES [DersSecimKalemleri] ([Id], [ListeId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersDuzeltmeTalepleri_Kullanicilar_IsteyenKullaniciId] FOREIGN KEY ([IsteyenKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DersDuzeltmeTalepleri_Kullanicilar_KapatanKullaniciId] FOREIGN KEY ([KapatanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE INDEX [IX_DersDuzeltmeTalepleri_IsteyenKullaniciId] ON [DersDuzeltmeTalepleri] ([IsteyenKullaniciId]);
GO

CREATE INDEX [IX_DersDuzeltmeTalepleri_KalemId_ListeId] ON [DersDuzeltmeTalepleri] ([KalemId], [ListeId]);
GO

CREATE INDEX [IX_DersDuzeltmeTalepleri_KapatanKullaniciId] ON [DersDuzeltmeTalepleri] ([KapatanKullaniciId]);
GO

CREATE UNIQUE INDEX [IX_DersDuzeltmeTalepleri_ListeId_KalemId] ON [DersDuzeltmeTalepleri] ([ListeId], [KalemId]) WHERE [KapatilmaAni] IS NULL;
GO

CREATE TRIGGER [TR_DersDuzeltmeTalepleri_Koru] ON [DersDuzeltmeTalepleri]
AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.Id=d.Id WHERE i.Id IS NULL)
        THROW 51000, N'Ders düzeltme isteği silinemez.', 1;
    IF EXISTS (SELECT 1 FROM deleted d JOIN inserted i ON i.Id=d.Id WHERE
        d.KapatilmaAni IS NOT NULL OR i.ListeId<>d.ListeId OR i.KalemId<>d.KalemId OR
        i.IsteyenKullaniciId<>d.IsteyenKullaniciId OR i.IstekAni<>d.IstekAni OR
        i.Gerekce COLLATE Latin1_General_100_BIN2 <> d.Gerekce COLLATE Latin1_General_100_BIN2)
        THROW 51000, N'Ders düzeltme isteğinin geçmişi değiştirilemez.', 1;
END
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261020171451_DersBazindaDuzeltmeTalebi', N'10.0.16');
GO

ALTER TABLE [DersSablonlari] ADD [MufredatId] uniqueidentifier NULL;
GO

CREATE TABLE [Mufredatlar] (
    [Id] uniqueidentifier NOT NULL,
    [Ad] nvarchar(100) NOT NULL,
    [BaslangicYili] int NULL,
    [EtkinMi] bit NOT NULL,
    [OlusturanKullaniciId] uniqueidentifier NOT NULL,
    [OlusturmaAni] datetimeoffset NOT NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_Mufredatlar] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Mufredat_Baslangic] CHECK ([BaslangicYili] IS NULL OR [BaslangicYili] BETWEEN 2 AND 9998),
    CONSTRAINT [FK_Mufredatlar_Kullanicilar_OlusturanKullaniciId] FOREIGN KEY ([OlusturanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION
);
GO

CREATE INDEX [IX_DersSablonlari_MufredatId] ON [DersSablonlari] ([MufredatId]);
GO

CREATE UNIQUE INDEX [IX_Mufredatlar_Ad] ON [Mufredatlar] ([Ad]);
GO

CREATE UNIQUE INDEX [IX_Mufredatlar_BaslangicYili] ON [Mufredatlar] ([BaslangicYili]) WHERE [BaslangicYili] IS NOT NULL;
GO

CREATE INDEX [IX_Mufredatlar_OlusturanKullaniciId] ON [Mufredatlar] ([OlusturanKullaniciId]);
GO

ALTER TABLE [DersSablonlari] ADD CONSTRAINT [FK_DersSablonlari_Mufredatlar_MufredatId] FOREIGN KEY ([MufredatId]) REFERENCES [Mufredatlar] ([Id]) ON DELETE NO ACTION;
GO

IF EXISTS (SELECT 1 FROM DersSablonlari WHERE HedefBolum=N'Bilgisayar Mühendisliği'
    AND ISNULL(MufredatAdi,N'') NOT IN (N'Yeni Müfredat (2023 ve sonrası)',N'Eski Müfredat (2023 öncesi)',N'Bilgisayar Mühendisliği Yan Dal Müfredatı'))
    THROW 51000, N'Bilinmeyen müfredat adı: geçişten önce açık eşleştirme gerekli.', 1;
DECLARE @Eski uniqueidentifier=NEWID(), @Yeni uniqueidentifier=NEWID();
IF EXISTS (SELECT 1 FROM DersSablonlari WHERE HedefBolum=N'Bilgisayar Mühendisliği')
BEGIN
    DECLARE @Actor uniqueidentifier=(SELECT TOP(1) OlusturanKullaniciId FROM DersSablonlari WHERE HedefBolum=N'Bilgisayar Mühendisliği' ORDER BY Id);
    INSERT INTO Mufredatlar(Id,Ad,BaslangicYili,EtkinMi,OlusturanKullaniciId,OlusturmaAni)
    VALUES (@Eski,N'Eski Müfredat',NULL,1,@Actor,SYSDATETIMEOFFSET()),(@Yeni,N'Yeni Müfredat',2023,1,@Actor,SYSDATETIMEOFFSET());
    UPDATE DersSablonlari SET MufredatId=CASE WHEN MufredatAdi=N'Eski Müfredat (2023 öncesi)' THEN @Eski ELSE @Yeni END
    WHERE HedefBolum=N'Bilgisayar Mühendisliği';
    IF NOT EXISTS (SELECT 1 FROM DersSablonlari WHERE MufredatId=@Eski AND Tur=2)
        INSERT INTO DersSablonlari(Id,MufredatId,Tur,HedefBolum,KaynakAnaDal,Ad,MufredatNo,MufredatAdi,EtkinMi,OlusturanKullaniciId,OlusturulmaAni)
        SELECT NEWID(),@Eski,2,N'Bilgisayar Mühendisliği',NULL,N'Bilgisayar Mühendisliği',
            ISNULL(MAX(MufredatNo),0)+1,N'Eski Müfredat',1,@Actor,SYSDATETIMEOFFSET()
        FROM DersSablonlari WHERE Tur=2 AND HedefBolum=N'Bilgisayar Mühendisliği';
END
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261020173553_OrtakMufredatSurumleri', N'10.0.16');
GO

ALTER TABLE [DersDenemeSurumleri] ADD [SayisalNot] decimal(5,2) NULL;
GO

ALTER TABLE [DersDenemeSurumleri] ADD CONSTRAINT [CK_DersDenemeSurumu_SayisalNot] CHECK ([SayisalNot] IS NULL OR [SayisalNot] BETWEEN 0 AND 100);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261020191730_SayisalNotAlani', N'10.0.16');
GO

ALTER TABLE [PersonelGorusmeBilgileri] ADD [IletisimEpostasi] nvarchar(254) NULL;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261022052705_SohbetIletisimEpostasi', N'10.0.16');
GO

ALTER TABLE [DersSecimleri] ADD [MazeretliMi] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

CREATE TABLE [KaynakAnaDallar] (
    [Id] uniqueidentifier NOT NULL,
    [Tur] int NOT NULL,
    [Ad] nvarchar(128) NOT NULL,
    [EtkinMi] bit NOT NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_KaynakAnaDallar] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_KaynakAnaDal_Tur] CHECK ([Tur] IN (1,2))
);
GO

CREATE UNIQUE INDEX [IX_KaynakAnaDallar_Tur_Ad] ON [KaynakAnaDallar] ([Tur], [Ad]);
GO

INSERT INTO KaynakAnaDallar (Id,Tur,Ad,EtkinMi)
SELECT NEWID(),v.Tur,v.Ad,1 FROM (VALUES
(1,N'Elektrik-Elektronik Mühendisliği'),(1,N'Makine Mühendisliği'),
(2,N'Elektrik-Elektronik Mühendisliği'),(2,N'Matematik'),(2,N'Fizik'),(2,N'İstatistik')) v(Tur,Ad);
INSERT INTO KaynakAnaDallar (Id,Tur,Ad,EtkinMi)
SELECT NEWID(),t.Tur,t.KaynakAnaDal,1 FROM DersSablonlari t
WHERE t.KaynakAnaDal IS NOT NULL AND NOT EXISTS
(SELECT 1 FROM KaynakAnaDallar d WHERE d.Tur=t.Tur AND d.Ad=t.KaynakAnaDal)
GROUP BY t.Tur,t.KaynakAnaDal;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261025022622_KaynakAnaDalVeMazeretliKayit', N'10.0.16');
GO

CREATE TABLE [SecmeliKontenjanlar] (
    [DonemId] uniqueidentifier NOT NULL,
    [DersKodu] nvarchar(50) NOT NULL,
    [Ortak] int NULL,
    [Cap] int NULL,
    [YanDal] int NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_SecmeliKontenjanlar] PRIMARY KEY ([DonemId], [DersKodu]),
    CONSTRAINT [CK_SecmeliKontenjan_Sinir] CHECK (([Ortak] IS NULL AND [Cap] IS NULL AND [YanDal] IS NULL) OR ([Ortak] IS NOT NULL AND [Ortak] >= 0 AND [Cap] IS NULL AND [YanDal] IS NULL) OR ([Ortak] IS NULL AND [Cap] IS NOT NULL AND [YanDal] IS NOT NULL AND [Cap] >= 0 AND [YanDal] >= 0)),
    CONSTRAINT [FK_SecmeliKontenjanlar_Donemler_DonemId] FOREIGN KEY ([DonemId]) REFERENCES [Donemler] ([Id]) ON DELETE NO ACTION
);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261122203841_SecmeliDersKontenjani', N'10.0.16');
GO

CREATE TABLE [ProgramProtokolleri] (
    [ProgramId] uniqueidentifier NOT NULL,
    [ProtokolSurumu] nvarchar(80) NOT NULL,
    [Dayanak] nvarchar(500) NOT NULL,
    [AtayanKullaniciId] uniqueidentifier NOT NULL,
    [AtamaAni] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ProgramProtokolleri] PRIMARY KEY ([ProgramId]),
    CONSTRAINT [CK_ProgramProtokolleri_Dayanak] CHECK (LEN(LTRIM(RTRIM([Dayanak]))) > 0),
    CONSTRAINT [FK_ProgramProtokolleri_Kullanicilar_AtayanKullaniciId] FOREIGN KEY ([AtayanKullaniciId]) REFERENCES [Kullanicilar] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProgramProtokolleri_OgrenciProgramlari_ProgramId] FOREIGN KEY ([ProgramId]) REFERENCES [OgrenciProgramlari] ([Id]) ON DELETE NO ACTION
);
GO

CREATE INDEX [IX_ProgramProtokolleri_AtayanKullaniciId] ON [ProgramProtokolleri] ([AtayanKullaniciId]);
GO

EXEC(N'CREATE TRIGGER dbo.TR_ProgramProtokolleri_Koru
ON dbo.ProgramProtokolleri AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted)
        THROW 51000, N''Kaydedilmiş protokol bağı değiştirilemez veya silinemez.'', 1;
END');
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261130133710_ProgramProtokolu', N'10.0.16');
GO

ALTER TABLE [ProgramProtokolleri] ADD [TanimJson] nvarchar(max) NULL;
GO

EXEC(N'ALTER TABLE [ProgramProtokolleri] ADD CONSTRAINT [CK_ProgramProtokolleri_Tanim]
    CHECK ([TanimJson] IS NULL OR ISJSON([TanimJson]) = 1);');
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261130171559_ProtokolTanimKopyasi', N'10.0.16');
GO

ALTER TABLE [DegisiklikGecmisi] DROP CONSTRAINT [CK_Denetim_Aktor];
GO

ALTER TABLE [DegisiklikGecmisi] ADD CONSTRAINT [CK_Denetim_Aktor] CHECK ([YapanKullaniciId] IS NOT NULL OR ([VarlikTuru] = N'GuvenlikTalebi' AND [Islem] IN (N'GirisTalebi', N'ParolaSifirlamaTalebi')) OR ([VarlikTuru] = N'BelgeTaramaKaydi' AND [Islem] = N'BelgeTaramasiTamamlandi'));
GO

CREATE TABLE [BelgeTaramaKayitlari] (
    [Anahtar] nvarchar(40) NOT NULL,
    [IcerikTuru] nvarchar(120) NOT NULL,
    [Boyut] bigint NOT NULL,
    [Sha256] nvarchar(64) NOT NULL,
    [KayitAni] datetimeoffset NOT NULL,
    [TaramaAni] datetimeoffset NULL,
    [Durum] int NOT NULL,
    CONSTRAINT [PK_BelgeTaramaKayitlari] PRIMARY KEY ([Anahtar]),
    CONSTRAINT [CK_BelgeTarama_Durum] CHECK (([Durum] = 0 AND [TaramaAni] IS NULL) OR ([Durum] IN (1, 2) AND [TaramaAni] IS NOT NULL))
);
GO

CREATE INDEX [IX_BelgeTaramaKayitlari_Durum_KayitAni_Anahtar] ON [BelgeTaramaKayitlari] ([Durum], [KayitAni], [Anahtar]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261203172425_BelgeKarantinaTaramasi', N'10.0.16');
GO

