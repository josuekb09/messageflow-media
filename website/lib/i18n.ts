export const locales = ["en", "fr", "sw"] as const;

export type Locale = (typeof locales)[number];

export const localeNames: Record<Locale, string> = {
  en: "English",
  fr: "Français",
  sw: "Kiswahili",
};

export const localeHtmlLang: Record<Locale, string> = {
  en: "en",
  fr: "fr",
  sw: "sw",
};

export const defaultLocale: Locale = "en";

export const LOCALE_COOKIE = "messageflow-locale";
export const LOCALE_STORAGE_KEY = "messageflow-locale";

export function isLocale(value: string | null | undefined): value is Locale {
  return value === "en" || value === "fr" || value === "sw";
}

export type Dictionary = {
  header: {
    languageLabel: string;
    github: string;
  };
  hero: {
    eyebrow: string;
    title: string;
    subtitle: string;
    downloadMeta: string;
    whatsNew: string;
    secondaryCta: string;
  };
  nav: {
    video: string;
    tour: string;
    library: string;
    install: string;
  };
  screen: {
    label: string;
    caption: string;
    pause: string;
    play: string;
    bibleQuery: string;
    songQuery: string;
  };
  video: {
    title: string;
    lead: string;
    narration: string;
    unsupported: string;
  };
  walkthrough: {
    title: string;
    lead: string;
    items: Record<"bible" | "hymnal" | "editor" | "projected" | "settings", { title: string; body: string; alt: string }>;
  };
  about: {
    title: string;
    body: string;
  };
  solve: {
    title: string;
    items: { title: string; body: string }[];
  };
  download: {
    button: string;
    heading: string;
    pageTitle: string;
    pageSubtitle: string;
    note: string;
    safetyTitle: string;
    windowsBody: string;
    browserBody: string;
    checksum: string;
  };
  product: {
    title: string;
    lead: string;
    darkLabel: string;
    lightLabel: string;
    tour: {
      label: string;
      play: string;
      pause: string;
      slides: Record<"bible" | "songs" | "projection" | "light", { tab: string; caption: string; alt: string }>;
    };
  };
  features: {
    title: string;
    lead: string;
    items: { title: string; body: string }[];
    table: {
      caption: string;
      columns: { en: string; fr: string; sw: string };
      branham: string;
      frank: string;
      frankNote: string;
      bible: string;
      songs: string;
      notAvailable: string;
      hymnal: string;
      hymnalNote: string;
    };
  };
  install: {
    title: string;
    lead: string;
    steps: { n: string; title: string; body: string }[];
  };
  cta: {
    title: string;
    body: string;
  };
  footer: {
    blurb: string;
    github: string;
    contact: string;
    sources: string;
    sourceVoiceOfGod: string;
    sourceKrefeld: string;
    sourceBroadcasts: string;
    resources: string;
    download: string;
    license: string;
    copyright: string;
    legal: string[];
  };
  feedback: {
    title: string;
    pageSubtitle: string;
    lead: string;
    calloutTitle: string;
    calloutBody: string;
    calloutCta: string;
    nameLabel: string;
    nameOptional: string;
    namePlaceholder: string;
    emailLabel: string;
    emailPlaceholder: string;
    categoryLabel: string;
    categories: {
      comment: string;
      feature: string;
      bug: string;
    };
    messageLabel: string;
    messagePlaceholder: string;
    submit: string;
    submitting: string;
    again: string;
    success: string;
    successDetail: string;
    error: string;
    errorConfig: string;
    errorValidation: string;
    emailInvalid: string;
    messageRequired: string;
  };
  notify: {
    downloadStarted: string;
    title: string;
    body: string;
    accept: string;
    decline: string;
    emailLabel: string;
    emailPlaceholder: string;
    submit: string;
    submitting: string;
    privacy: string;
    emailInvalid: string;
    error: string;
    successTitle: string;
    successBody: string;
    close: string;
  };
  subscription: {
    confirmTitle: string;
    confirmBody: string;
    confirmButton: string;
    confirming: string;
    confirmedTitle: string;
    confirmedBody: string;
    expiredTitle: string;
    expiredBody: string;
    invalidTitle: string;
    invalidBody: string;
    unsubscribeTitle: string;
    unsubscribeBody: string;
    unsubscribeButton: string;
    unsubscribing: string;
    unsubscribedTitle: string;
    unsubscribedBody: string;
    unsubscribeInvalidBody: string;
    error: string;
    home: string;
  };
};

export const dictionaries: Record<Locale, Dictionary> = {
  en: {
    header: {
      languageLabel: "Language",
      github: "GitHub",
    },
    hero: {
      eyebrow: "Free for churches · Windows 10 & 11",
      title: "Find the sermon, verse, or song. Put it on the screen.",
      subtitle:
        "MessageFlow Media is free projection software for church media teams. Search Brother Branham's sermons, Brother Frank's publications, the Bible, and the songbook — then project the exact paragraph or verse on the second screen, online or off.",
      downloadMeta: "Version {version}, about {size}",
      whatsNew: "New in {version}: larger text and titles, every verse and song section whole on one screen, an exact search inside a sermon, and 45 more Brother Frank documents in English.",
      secondaryCta: "Watch the video",
    },
    download: {
      button: "Download for Windows",
      heading: "Ready for Sunday morning",
      pageTitle: "Download for Windows",
      pageSubtitle: "Version {version}, released {date}. Windows 10 / 11.",
      note: "About {size}, for Windows 10 and 11. Free, with no account needed.",
      safetyTitle: "A quick tip",
      windowsBody: "If Windows shows a blue warning, click “More info”, then “Run anyway”.",
      browserBody: "If your browser asks whether to keep the file, choose “Keep”.",
      checksum: "SHA-256 of the installer, to check your download: {sha}",
    },
    product: {
      title: "One screen to operate. A clean window to project.",
      lead: "The media team works on the computer. The congregation sees only the projection window — in the theme that suits the room.",
      darkLabel: "Dark theme",
      lightLabel: "Light theme",
      tour: {
        label: "App tour",
        play: "Play the slideshow",
        pause: "Pause the slideshow",
        slides: {
          bible: {
            tab: "Bible",
            caption: "Type a reference or a keyword. The list goes straight to the verse you asked for.",
            alt: "MessageFlow Media, Bible tab: John 3:16 in the King James Version, shown in the preview with Project, Previous Verse, and Next Verse buttons.",
          },
          songs: {
            tab: "Songs",
            caption: "Open a song and move through its sections, one slide at a time.",
            alt: "MessageFlow Media, Songs tab: the song list, the sections of the selected song, and Previous Section and Next Section buttons.",
          },
          projection: {
            tab: "Projection",
            caption: "The congregation sees only the projection window: large, centred, easy to read.",
            alt: "The projection window: John 3:16 in large white text, centred on a black background.",
          },
          light: {
            tab: "Light theme",
            caption: "A light theme for bright rooms, with the same layout.",
            alt: "MessageFlow Media in the light theme, Bible tab with John 3:16 selected.",
          },
        },
      },
    },
    nav: {
      video: "Video",
      tour: "Walkthrough",
      library: "Library",
      install: "Install",
    },
    screen: {
      label: "Example of the projection screen",
      caption: "What the congregation sees, word for word as printed.",
      pause: "Pause the example",
      play: "Play the example",
      bibleQuery: "1 Thessalonians 4, then “Lord descend shout”",
      songQuery: "I surrender all",
    },
    video: {
      title: "See it at work",
      lead: "A 90-second walkthrough: a sermon, a Bible chapter, a hymn, and a song of your own.",
      narration: "Narration",
      unsupported: "Your browser cannot play this video.",
    },
    walkthrough: {
      title: "A service, step by step",
      lead: "Real screens, taken in version 1.0.13. Since 1.0.14, the projected text and titles are larger.",
      items: {
        bible: {
          title: "Search inside one book or chapter",
          body: "Type a book and chapter, such as 1 Thessalonians 4, then click “Search a phrase in…”. A second box searches only there, so the words you heard lead straight to the verse.",
          alt: "Bible tab: 1 Thessalonians 4 typed, a second box searching “Lord descend shout” inside that chapter, and verse 16 found.",
        },
        hymnal: {
          title: "The Christian Hymnal, verse by verse",
          body: "Every hymn opens with its verses and chorus in order, and the key for the musicians. The arrow keys move through the hymn on the projector.",
          alt: "Songs tab: hymn 25, I Surrender All, from The Christian Hymnal in the key of E flat, with its verses and chorus.",
        },
        editor: {
          title: "Your church's own songs",
          body: "Type or paste the words, mark each slide as verse, chorus or bridge, and see exactly what the screen will show. The songs stay on your computer and are kept when MessageFlow updates.",
          alt: "New song window: title, key and author filled in, the words of the first verse, and a live preview of the projection.",
        },
        projected: {
          title: "Know what has already been shown",
          body: "Everything projected today gets a check mark with the time. The list folds away when you don't need it, and one click shows an item again.",
          alt: "A hymn marked as projected at 05:35, and the Already projected list with the items shown today.",
        },
        settings: {
          title: "In your language",
          body: "The whole app works in English, French and Kiswahili. In Settings, choose the projector screen and add your church logo.",
          alt: "Settings window with the language list open: English, Français, Kiswahili.",
        },
      },
    },
    about: {
      title: "What is MessageFlow Media?",
      body:
        "MessageFlow Media is a free Windows application for churches. It brings the sermons, the Bible, and the songs a congregation uses every week into one place, and puts the right passage on the projector in seconds. Everything is stored on the computer, so it keeps working even without an internet connection.",
    },
    solve: {
      title: "What we solve",
      items: [
        {
          title: "Faithful to the source",
          body: "The words on the screen come from the published book, sermon or songbook. Nothing is retyped during the service, and MessageFlow never rewrites, summarizes or translates a text.",
        },
        {
          title: "Ready in seconds",
          body: "Search by title, reference, paragraph number, or a line of a song, then project it on the second screen with one shortcut — while the service keeps moving.",
        },
        {
          title: "Free and offline",
          body: "Free for every church. Installed once, it runs entirely on your computer, with no account and no internet needed afterward.",
        },
      ],
    },
    features: {
      title: "What's in the library",
      lead: "Installed once, then available without internet.",
      items: [
        {
          title: "Sermons and publications",
          body: "Search by title, sermon code, year, phrase, or paragraph number, then project a single paragraph.",
        },
        {
          title: "The Bible",
          body: "Type a reference such as John 3:16, or a keyword. Move verse by verse with the arrow keys.",
        },
        {
          title: "Songs",
          body: "Find a song by its title or a line of the lyrics, then project it verse by verse, with the chorus where it belongs.",
        },
      ],
      table: {
        caption: "Content by language",
        columns: { en: "English", fr: "French", sw: "Kiswahili" },
        branham: "Brother Branham sermons",
        frank: "Brother Frank documents",
        frankNote: "English: 16 books and brochures, 76 circular letters, 100 meetings. French: 700 meetings.",
        bible: "Bible translation",
        songs: "Songs",
        notAvailable: "Not available",
        hymnal: "The Christian Hymnal",
        hymnalNote: "Hymns with their key, used with permission.",
      },
    },
    install: {
      title: "From download to projection",
      lead: "Four steps. No account, and no internet needed after installing.",
      steps: [
        {
          n: "01",
          title: "Download",
          body: "Click Download for Windows. The file is about {size} and works on Windows 10 and 11.",
        },
        {
          n: "02",
          title: "Install",
          body: "Open the downloaded file and follow the steps. If Windows shows a blue warning, click “More info”, then “Run anyway”. Needs about {space} of free space.",
        },
        {
          n: "03",
          title: "Connect the projector",
          body: "Plug in the projector or TV, press Win+P, and choose Extend.",
        },
        {
          n: "04",
          title: "Search and project",
          body: "Open MessageFlow Media, choose your language, find what you need, and press Ctrl+P.",
        },
      ],
    },
    cta: {
      title: "Bring it to your church",
      body: "MessageFlow Media is free. Download it, install it, and you're ready for the next service.",
    },
    footer: {
      blurb:
        "Free Windows software for church media teams: sermons, the Bible, and songs, fully offline.",
      github: "GitHub",
      contact: "Contact",
      sources: "Original sources",
      sourceVoiceOfGod: "Voice of God Recordings",
      sourceKrefeld: "Freie Volksmission Krefeld",
      sourceBroadcasts: "Weekly sermon transmissions",
      resources: "Resources",
      download: "Download",
      license: "License",
      copyright: "© 2026 Josué Kabuya. All rights reserved.",
      legal: [
        "MessageFlow Media is an independent project, free for church use. It is not for sale and must not be used for fundraising.",
        "Sermons, Bible verses and songs are reproduced as they appear in their original sources. MessageFlow Media does not rewrite, summarize or translate them.",
        "Sermons, Bibles and songs belong to their authors and publishers. Please respect the rights of Voice of God Recordings, Freie Volksmission and all other owners of the original works.",
        "MessageFlow Media is not affiliated with or endorsed by Voice of God Recordings unless explicitly stated in writing.",
        "Brother Frank's documents are published by Freie Volksmission Krefeld; its website and broadcasts are linked above as the original sources. MessageFlow Media is not affiliated with or endorsed by Freie Volksmission.",
      ],
    },
    feedback: {
      title: "Feedback & support",
      pageSubtitle:
        "Share a comment, an idea, or a problem. We read every message.",
      lead: "The Windows app stays offline. Use this form to reach the MessageFlow team.",
      calloutTitle: "Questions or ideas?",
      calloutBody:
        "Send us a comment, an idea, or tell us about a problem. We are happy to help.",
      calloutCta: "Open the form",
      nameLabel: "Name",
      nameOptional: "(optional)",
      namePlaceholder: "Your name",
      emailLabel: "Email",
      emailPlaceholder: "you@example.com",
      categoryLabel: "Category",
      categories: {
        comment: "Comment",
        feature: "Idea",
        bug: "Problem",
      },
      messageLabel: "Message",
      messagePlaceholder: "How can we help?",
      submit: "Send message",
      submitting: "Sending…",
      again: "Send another message",
      success: "Your message was successfully sent.",
      successDetail:
        "Thank you for your feedback. We will get back to you if a reply is needed.",
      error: "Something went wrong. Please try again in a moment.",
      errorConfig: "Messages can’t be sent right now. Please try again later.",
      errorValidation: "Please check the highlighted fields.",
      emailInvalid: "Enter a valid email address.",
      messageRequired: "Enter a message.",
    },
    notify: {
      downloadStarted: "Your download has started.",
      title: "Want to be notified when a new version is released?",
      body: "We'll send you a short email when a new version of MessageFlow Media is ready. Nothing else.",
      accept: "Yes, notify me",
      decline: "No thanks",
      emailLabel: "Your email address",
      emailPlaceholder: "you@example.com",
      submit: "Notify me",
      submitting: "Sending…",
      privacy:
        "We only use your email to announce new versions. We never sell it, and you can unsubscribe at any time.",
      emailInvalid: "Enter a valid email address.",
      error: "Something went wrong. Please try again in a moment.",
      successTitle: "Check your inbox",
      successBody:
        "We sent you an email. Click the button inside to confirm. If you don't see it, look in your spam folder.",
      close: "Close",
    },
    subscription: {
      confirmTitle: "Confirm your email",
      confirmBody: "Click the button to start receiving an email when a new version is released.",
      confirmButton: "Confirm my email",
      confirming: "Confirming…",
      confirmedTitle: "You're subscribed",
      confirmedBody: "Thank you. We'll email you when a new version of MessageFlow Media is ready.",
      expiredTitle: "This link has expired",
      expiredBody: "Please sign up again: click Download for Windows and choose “Yes, notify me”.",
      invalidTitle: "This link is not valid",
      invalidBody: "It may already have been used. If you already confirmed, you're all set.",
      unsubscribeTitle: "Unsubscribe",
      unsubscribeBody:
        "Click the button to stop receiving emails about new versions. Your email address will be deleted.",
      unsubscribeButton: "Unsubscribe",
      unsubscribing: "Unsubscribing…",
      unsubscribedTitle: "You're unsubscribed",
      unsubscribedBody: "Your email address has been deleted. You won't receive any more emails from us.",
      unsubscribeInvalidBody: "This link is not valid. Please use the link from one of our emails.",
      error: "Something went wrong. Please try again in a moment.",
      home: "Back to the home page",
    },
  },
  fr: {
    header: {
      languageLabel: "Langue",
      github: "GitHub",
    },
    hero: {
      eyebrow: "Gratuit pour les églises · Windows 10 et 11",
      title: "Trouvez la prédication, le verset ou le cantique. Projetez-le.",
      subtitle:
        "MessageFlow Media est un logiciel de projection gratuit pour les équipes média des églises. Recherchez les prédications de frère Branham, les publications de frère Frank, la Bible et le recueil de cantiques, puis projetez le paragraphe ou le verset exact sur le second écran, avec ou sans Internet.",
      downloadMeta: "Version {version}, environ {size}",
      whatsNew: "Nouveau dans la {version} : un texte et des titres plus grands, chaque verset et chaque partie de chant en entier sur un seul écran, une recherche exacte dans une prédication, et 45 documents supplémentaires de frère Frank en anglais.",
      secondaryCta: "Voir la vidéo",
    },
    download: {
      button: "Télécharger pour Windows",
      heading: "Prêt pour le dimanche matin",
      pageTitle: "Télécharger pour Windows",
      pageSubtitle: "Version {version}, publiée en {date}. Windows 10 / 11.",
      note: "Environ {size}, pour Windows 10 et 11. Gratuit, sans compte.",
      safetyTitle: "Petit conseil",
      windowsBody: "Si Windows affiche un avertissement bleu, cliquez sur « Informations complémentaires », puis « Exécuter quand même ».",
      browserBody: "Si votre navigateur demande s'il faut conserver le fichier, choisissez « Conserver ».",
      checksum: "SHA-256 de l'installateur, pour vérifier votre téléchargement : {sha}",
    },
    product: {
      title: "Un écran pour piloter. Une fenêtre nette pour projeter.",
      lead: "L'équipe média travaille sur l'ordinateur. L'assemblée ne voit que la fenêtre de projection, dans le thème qui convient à la salle.",
      darkLabel: "Thème sombre",
      lightLabel: "Thème clair",
      tour: {
        label: "Visite de l'application",
        play: "Lancer le diaporama",
        pause: "Mettre le diaporama en pause",
        slides: {
          bible: {
            tab: "Bible",
            caption: "Tapez une référence ou un mot-clé. La liste va directement au verset demandé.",
            alt: "MessageFlow Media, onglet Bible : Jean 3:16 dans la version King James, affiché dans l'aperçu avec les boutons Projeter, Verset précédent et Verset suivant.",
          },
          songs: {
            tab: "Chants",
            caption: "Ouvrez un chant et passez d'une section à l'autre, diapositive par diapositive.",
            alt: "MessageFlow Media, onglet Chants : la liste des chants, les sections du chant choisi, et les boutons Section précédente et Section suivante.",
          },
          projection: {
            tab: "Projection",
            caption: "L'assemblée ne voit que la fenêtre de projection : grand texte, centré, facile à lire.",
            alt: "La fenêtre de projection : Jean 3:16 en grand texte blanc, centré sur fond noir.",
          },
          light: {
            tab: "Thème clair",
            caption: "Un thème clair pour les salles lumineuses, avec la même disposition.",
            alt: "MessageFlow Media en thème clair, onglet Bible avec Jean 3:16 sélectionné.",
          },
        },
      },
    },
    nav: {
      video: "Vidéo",
      tour: "Visite",
      library: "Bibliothèque",
      install: "Installation",
    },
    screen: {
      label: "Exemple de l'écran de projection",
      caption: "Ce que voit l'assemblée, mot pour mot comme dans le livre.",
      pause: "Mettre l'exemple en pause",
      play: "Relancer l'exemple",
      bibleQuery: "1 Thessalonians 4, puis « Lord descend shout »",
      songQuery: "I surrender all",
    },
    video: {
      title: "Voir l'application en action",
      lead: "Une visite de 90 secondes : une prédication, un chapitre de la Bible, un cantique et un chant de votre église.",
      narration: "Commentaire",
      unsupported: "Votre navigateur ne peut pas lire cette vidéo.",
    },
    walkthrough: {
      title: "Un culte, étape par étape",
      lead: "De vrais écrans, pris dans la version 1.0.13. Depuis la 1.0.14, le texte projeté et les titres sont plus grands.",
      items: {
        bible: {
          title: "Chercher dans un livre ou un chapitre",
          body: "Tapez un livre et un chapitre, par exemple 1 Thessaloniciens 4, puis cliquez sur « Chercher une phrase dans… ». Une deuxième case cherche seulement là : les mots que vous avez entendus mènent droit au verset.",
          alt: "Onglet Bible : 1 Thessalonians 4 tapé, une deuxième case qui cherche « Lord descend shout » dans ce chapitre, et le verset 16 trouvé.",
        },
        hymnal: {
          title: "The Christian Hymnal, couplet par couplet",
          body: "Chaque cantique s'ouvre avec ses couplets et son refrain dans l'ordre, et la tonalité pour les musiciens. Les flèches font avancer le cantique sur le projecteur.",
          alt: "Onglet Chants : le cantique 25, I Surrender All, de The Christian Hymnal en mi bémol, avec ses couplets et son refrain.",
        },
        editor: {
          title: "Les chants de votre église",
          body: "Tapez ou collez les paroles, indiquez couplet, refrain ou pont pour chaque diapositive, et voyez exactement ce que l'écran affichera. Les chants restent sur votre ordinateur et sont gardés lors des mises à jour.",
          alt: "Fenêtre Nouveau chant : titre, tonalité et auteur remplis, les paroles du premier couplet et l'aperçu de la projection.",
        },
        projected: {
          title: "Savoir ce qui a déjà été projeté",
          body: "Tout ce qui est projeté aujourd'hui reçoit une coche avec l'heure. La liste se replie quand vous n'en avez pas besoin, et un clic réaffiche un élément.",
          alt: "Un cantique marqué comme projeté à 05:35, et la liste Déjà projeté avec les éléments affichés aujourd'hui.",
        },
        settings: {
          title: "Dans votre langue",
          body: "Toute l'application fonctionne en français, en anglais et en kiswahili. Dans Réglages, choisissez l'écran du projecteur et ajoutez le logo de votre église.",
          alt: "Fenêtre Réglages avec la liste des langues ouverte : English, Français, Kiswahili.",
        },
      },
    },
    about: {
      title: "Qu'est-ce que MessageFlow Media ?",
      body:
        "MessageFlow Media est une application Windows gratuite destinée aux églises. Elle réunit en un seul endroit les prédications, la Bible et les cantiques qu'une assemblée utilise chaque semaine, et affiche le bon passage au projecteur en quelques secondes. Tout est enregistré sur l'ordinateur : elle continue de fonctionner même sans connexion Internet.",
    },
    solve: {
      title: "Ce que nous apportons",
      items: [
        {
          title: "Fidèle à la source",
          body: "Les paroles affichées viennent du livre, de la prédication ou du recueil publié. Rien n'est ressaisi pendant le culte, et MessageFlow ne réécrit, ne résume et ne traduit jamais un texte.",
        },
        {
          title: "Prêt en quelques secondes",
          body: "Recherchez par titre, référence, numéro de paragraphe ou ligne de cantique, puis projetez sur le second écran d'un seul raccourci, sans interrompre le culte.",
        },
        {
          title: "Gratuit et hors ligne",
          body: "Gratuit pour toutes les églises. Une fois installé, il fonctionne entièrement sur votre ordinateur, sans compte et sans Internet par la suite.",
        },
      ],
    },
    features: {
      title: "Ce que contient la bibliothèque",
      lead: "Installée une fois, puis disponible sans Internet.",
      items: [
        {
          title: "Prédications et publications",
          body: "Recherchez par titre, code de prédication, année, expression ou numéro de paragraphe, puis projetez un seul paragraphe.",
        },
        {
          title: "La Bible",
          body: "Tapez une référence comme Jean 3:16, ou un mot-clé. Avancez verset par verset avec les flèches.",
        },
        {
          title: "Cantiques",
          body: "Trouvez un cantique par son titre ou une ligne des paroles, puis projetez-le couplet par couplet, avec le refrain au bon endroit.",
        },
      ],
      table: {
        caption: "Contenu par langue",
        columns: { en: "Anglais", fr: "Français", sw: "Kiswahili" },
        branham: "Prédications de frère Branham",
        frank: "Documents de frère Frank",
        frankNote: "Anglais : 16 livres et brochures, 76 lettres circulaires, 100 réunions. Français : 700 réunions.",
        bible: "Traduction de la Bible",
        songs: "Cantiques",
        notAvailable: "Non disponible",
        hymnal: "The Christian Hymnal",
        hymnalNote: "Cantiques avec leur tonalité, utilisés avec permission.",
      },
    },
    install: {
      title: "Du téléchargement à la projection",
      lead: "Quatre étapes. Aucun compte, et aucune connexion Internet après l'installation.",
      steps: [
        {
          n: "01",
          title: "Télécharger",
          body: "Cliquez sur Télécharger pour Windows. Le fichier fait environ {size} et fonctionne sous Windows 10 et 11.",
        },
        {
          n: "02",
          title: "Installer",
          body: "Ouvrez le fichier téléchargé et suivez les étapes. Si Windows affiche un avertissement bleu, cliquez sur « Informations complémentaires », puis « Exécuter quand même ». Prévoyez environ {space} d'espace libre.",
        },
        {
          n: "03",
          title: "Brancher le projecteur",
          body: "Branchez le projecteur ou le téléviseur, appuyez sur Win+P et choisissez Étendre.",
        },
        {
          n: "04",
          title: "Rechercher et projeter",
          body: "Ouvrez MessageFlow Media, choisissez la langue, trouvez ce qu'il vous faut et appuyez sur Ctrl+P.",
        },
      ],
    },
    cta: {
      title: "Pour votre église",
      body: "MessageFlow Media est gratuit. Téléchargez-le, installez-le, et vous êtes prêts pour le prochain culte.",
    },
    footer: {
      blurb:
        "Logiciel Windows gratuit pour les équipes média des églises : prédications, Bible et cantiques, entièrement hors ligne.",
      github: "GitHub",
      contact: "Contact",
      sources: "Sources originales",
      sourceVoiceOfGod: "Voice of God Recordings",
      sourceKrefeld: "Freie Volksmission Krefeld",
      sourceBroadcasts: "Retransmissions hebdomadaires des prédications",
      resources: "Ressources",
      download: "Télécharger",
      license: "Licence",
      copyright: "© 2026 Josué Kabuya. Tous droits réservés.",
      legal: [
        "MessageFlow Media est un projet indépendant, gratuit pour l'usage des églises. Il n'est pas à vendre et ne doit pas servir à des collectes de fonds.",
        "Les prédications, les versets bibliques et les cantiques sont reproduits tels qu'ils figurent dans leurs sources originales. MessageFlow Media ne les réécrit pas, ne les résume pas et ne les traduit pas.",
        "Les prédications, les Bibles et les cantiques appartiennent à leurs auteurs et à leurs éditeurs. Merci de respecter les droits de Voice of God Recordings, de la Freie Volksmission et de tous les autres titulaires des œuvres originales.",
        "MessageFlow Media n'est ni affilié à Voice of God Recordings ni approuvé par lui, sauf mention écrite explicite.",
        "Les documents de frère Frank sont publiés par la Freie Volksmission Krefeld ; son site et ses retransmissions sont indiqués ci-dessus comme sources originales. MessageFlow Media n'est ni affilié à la Freie Volksmission ni approuvé par elle.",
      ],
    },
    feedback: {
      title: "Avis et assistance",
      pageSubtitle:
        "Partagez un commentaire, une idée ou un problème. Nous lisons chaque message.",
      lead: "L'application Windows reste hors ligne. Utilisez ce formulaire pour contacter l'équipe MessageFlow.",
      calloutTitle: "Une question ou une idée ?",
      calloutBody:
        "Envoyez-nous un commentaire, une idée, ou signalez-nous un problème. Nous sommes heureux de vous aider.",
      calloutCta: "Ouvrir le formulaire",
      nameLabel: "Nom",
      nameOptional: "(facultatif)",
      namePlaceholder: "Votre nom",
      emailLabel: "E-mail",
      emailPlaceholder: "vous@exemple.com",
      categoryLabel: "Catégorie",
      categories: {
        comment: "Commentaire",
        feature: "Idée",
        bug: "Problème",
      },
      messageLabel: "Message",
      messagePlaceholder: "Comment pouvons-nous vous aider ?",
      submit: "Envoyer",
      submitting: "Envoi…",
      again: "Envoyer un autre message",
      success: "Votre message a été envoyé avec succès.",
      successDetail:
        "Merci pour votre avis. Nous vous répondrons si une réponse est nécessaire.",
      error: "Une erreur s'est produite. Veuillez réessayer dans un instant.",
      errorConfig: "Les messages ne peuvent pas être envoyés pour le moment. Veuillez réessayer plus tard.",
      errorValidation: "Veuillez vérifier les champs indiqués.",
      emailInvalid: "Saisissez une adresse e-mail valide.",
      messageRequired: "Saisissez un message.",
    },
    notify: {
      downloadStarted: "Votre téléchargement a commencé.",
      title: "Voulez-vous être prévenu quand une nouvelle version sort ?",
      body: "Nous vous enverrons un court e-mail quand une nouvelle version de MessageFlow Media sera prête. Rien d'autre.",
      accept: "Oui, prévenez-moi",
      decline: "Non merci",
      emailLabel: "Votre adresse e-mail",
      emailPlaceholder: "vous@exemple.com",
      submit: "Me prévenir",
      submitting: "Envoi…",
      privacy:
        "Nous utilisons votre e-mail uniquement pour annoncer les nouvelles versions. Nous ne le vendons jamais, et vous pouvez vous désabonner à tout moment.",
      emailInvalid: "Saisissez une adresse e-mail valide.",
      error: "Une erreur s'est produite. Veuillez réessayer dans un instant.",
      successTitle: "Consultez votre boîte de réception",
      successBody:
        "Nous vous avons envoyé un e-mail. Cliquez sur le bouton qu'il contient pour confirmer. Si vous ne le voyez pas, regardez dans les courriers indésirables.",
      close: "Fermer",
    },
    subscription: {
      confirmTitle: "Confirmez votre adresse e-mail",
      confirmBody: "Cliquez sur le bouton pour recevoir un e-mail à chaque nouvelle version.",
      confirmButton: "Confirmer mon adresse",
      confirming: "Confirmation…",
      confirmedTitle: "Vous êtes inscrit",
      confirmedBody: "Merci. Nous vous écrirons quand une nouvelle version de MessageFlow Media sera prête.",
      expiredTitle: "Ce lien a expiré",
      expiredBody: "Veuillez vous inscrire à nouveau : cliquez sur Télécharger pour Windows et choisissez « Oui, prévenez-moi ».",
      invalidTitle: "Ce lien n'est pas valide",
      invalidBody: "Il a peut-être déjà été utilisé. Si vous avez déjà confirmé, tout est en ordre.",
      unsubscribeTitle: "Se désabonner",
      unsubscribeBody:
        "Cliquez sur le bouton pour ne plus recevoir d'e-mails sur les nouvelles versions. Votre adresse sera supprimée.",
      unsubscribeButton: "Me désabonner",
      unsubscribing: "Désabonnement…",
      unsubscribedTitle: "Vous êtes désabonné",
      unsubscribedBody: "Votre adresse e-mail a été supprimée. Vous ne recevrez plus d'e-mails de notre part.",
      unsubscribeInvalidBody: "Ce lien n'est pas valide. Veuillez utiliser le lien de l'un de nos e-mails.",
      error: "Une erreur s'est produite. Veuillez réessayer dans un instant.",
      home: "Retour à l'accueil",
    },
  },
  sw: {
    header: {
      languageLabel: "Lugha",
      github: "GitHub",
    },
    hero: {
      eyebrow: "Bure kwa makanisa · Windows 10 na 11",
      title: "Pata hubiri, mstari au wimbo. Uonyeshe kwenye skrini.",
      subtitle:
        "MessageFlow Media ni programu ya bure ya kuonyesha maandiko kwa timu za media za kanisa. Tafuta mahubiri ya Ndugu Branham, machapisho ya Ndugu Frank, Biblia na kitabu cha nyimbo, kisha onyesha aya au mstari unaohitajika kwenye skrini ya pili, ukiwa na intaneti au bila.",
      downloadMeta: "Toleo {version}, takriban {size}",
      whatsNew: "Mpya katika toleo {version}: maandishi na vichwa vikubwa zaidi, mistari ya Biblia na sehemu za nyimbo zinazoonekana kamili kwenye skrini moja, utafutaji sahihi ndani ya hubiri, na nyaraka 45 zaidi za Ndugu Frank kwa Kiingereza.",
      secondaryCta: "Tazama video",
    },
    download: {
      button: "Pakua kwa Windows",
      heading: "Tayari kwa ibada ya Jumapili",
      pageTitle: "Pakua kwa Windows",
      pageSubtitle: "Toleo {version}, lililotolewa {date}. Windows 10 / 11.",
      note: "Takriban {size}, kwa Windows 10 na 11. Bure, bila akaunti.",
      safetyTitle: "Kidokezo kidogo",
      windowsBody: "Ikiwa Windows inaonyesha onyo la buluu, bonyeza “More info”, kisha “Run anyway”.",
      browserBody: "Ikiwa kivinjari kinauliza kama uhifadhi faili, chagua “Keep”.",
      checksum: "SHA-256 ya kisakinishi, ili kuthibitisha upakuaji wako: {sha}",
    },
    product: {
      title: "Skrini moja ya kuendesha. Dirisha safi la kuonyesha.",
      lead: "Timu ya media inafanya kazi kwenye kompyuta. Kusanyiko linaona dirisha la onyesho tu, katika mandhari yanayofaa ukumbi.",
      darkLabel: "Mandhari meusi",
      lightLabel: "Mandhari meupe",
      tour: {
        label: "Ziara ya programu",
        play: "Endesha onyesho la slaidi",
        pause: "Simamisha onyesho la slaidi",
        slides: {
          bible: {
            tab: "Biblia",
            caption: "Andika rejea au neno. Orodha inaenda moja kwa moja kwenye mstari ulioomba.",
            alt: "MessageFlow Media, kichupo cha Biblia: Yohana 3:16 katika King James Version, kwenye hakikisho pamoja na vitufe vya Project, Previous Verse na Next Verse.",
          },
          songs: {
            tab: "Nyimbo",
            caption: "Fungua wimbo na upitie sehemu zake, slaidi moja baada ya nyingine.",
            alt: "MessageFlow Media, kichupo cha Nyimbo: orodha ya nyimbo, sehemu za wimbo uliochaguliwa, na vitufe vya Previous Section na Next Section.",
          },
          projection: {
            tab: "Onyesho",
            caption: "Kusanyiko linaona dirisha la onyesho tu: herufi kubwa, katikati, rahisi kusoma.",
            alt: "Dirisha la onyesho: Yohana 3:16 kwa herufi kubwa nyeupe, katikati ya mandharinyuma meusi.",
          },
          light: {
            tab: "Mandhari meupe",
            caption: "Mandhari meupe kwa vyumba vyenye mwanga, kwa mpangilio uleule.",
            alt: "MessageFlow Media katika mandhari meupe, kichupo cha Biblia na Yohana 3:16 kimechaguliwa.",
          },
        },
      },
    },
    nav: {
      video: "Video",
      tour: "Ziara",
      library: "Maktaba",
      install: "Kusakinisha",
    },
    screen: {
      label: "Mfano wa skrini ya onyesho",
      caption: "Kile ambacho kusanyiko linaona, neno kwa neno kama kitabuni.",
      pause: "Simamisha mfano",
      play: "Endesha mfano",
      bibleQuery: "1 Thessalonians 4, kisha “Lord descend shout”",
      songQuery: "I surrender all",
    },
    video: {
      title: "Tazama ikifanya kazi",
      lead: "Ziara ya sekunde 90: hubiri, sura ya Biblia, wimbo wa kitabu, na wimbo wa kanisa lako.",
      narration: "Sauti ya maelezo",
      unsupported: "Kivinjari chako hakiwezi kucheza video hii.",
    },
    walkthrough: {
      title: "Ibada, hatua kwa hatua",
      lead: "Picha halisi za programu, toleo 1.0.13. Tangu toleo 1.0.14, maandishi na vichwa vinavyoonyeshwa ni vikubwa zaidi.",
      items: {
        bible: {
          title: "Tafuta ndani ya kitabu au sura moja",
          body: "Andika kitabu na sura, kama 1 Wathesalonike 4, kisha bofya kitufe cha kutafuta maneno ndani yake. Kisanduku cha pili kinatafuta hapo tu, na maneno uliyosikia yanakupeleka moja kwa moja kwenye mstari.",
          alt: "Kichupo cha Biblia: 1 Thessalonians 4 imeandikwa, kisanduku cha pili kinatafuta “Lord descend shout” ndani ya sura hiyo, na mstari wa 16 umepatikana.",
        },
        hymnal: {
          title: "The Christian Hymnal, ubeti kwa ubeti",
          body: "Kila wimbo unafunguka na beti zake na kiitikio kwa mpangilio, pamoja na ufunguo kwa wanamuziki. Vitufe vya mishale vinasogeza wimbo kwenye projekta.",
          alt: "Kichupo cha Nyimbo: wimbo wa 25, I Surrender All, kutoka The Christian Hymnal, pamoja na beti zake na kiitikio.",
        },
        editor: {
          title: "Nyimbo za kanisa lako",
          body: "Andika au bandika maneno, weka kila slaidi kama ubeti, kiitikio au daraja, na uone sawasawa kile skrini itaonyesha. Nyimbo zinabaki kwenye kompyuta yako na hazipotei MessageFlow inaposasishwa.",
          alt: "Dirisha la wimbo mpya: kichwa, ufunguo na mtunzi vimejazwa, maneno ya ubeti wa kwanza, na hakikisho la onyesho.",
        },
        projected: {
          title: "Jua kile ambacho tayari kimeonyeshwa",
          body: "Kila kilichoonyeshwa leo kinapata alama ya tiki na saa. Orodha inajikunja usipoihitaji, na kubofya mara moja kunakionyesha tena.",
          alt: "Wimbo umewekwa alama kuwa ulionyeshwa saa 05:35, na orodha ya vitu ambavyo tayari vimeonyeshwa leo.",
        },
        settings: {
          title: "Kwa lugha yako",
          body: "Programu nzima inafanya kazi kwa Kiingereza, Kifaransa na Kiswahili. Katika Mipangilio, chagua skrini ya projekta na uongeze nembo ya kanisa lako.",
          alt: "Dirisha la Mipangilio likiwa na orodha ya lugha wazi: English, Français, Kiswahili.",
        },
      },
    },
    about: {
      title: "MessageFlow Media ni nini?",
      body:
        "MessageFlow Media ni programu ya Windows ya bure kwa makanisa. Inaweka pamoja mahubiri, Biblia na nyimbo ambazo kusanyiko hutumia kila wiki, na kuweka kifungu sahihi kwenye projekta kwa sekunde chache. Kila kitu kimehifadhiwa kwenye kompyuta, kwa hiyo inaendelea kufanya kazi hata bila intaneti.",
    },
    solve: {
      title: "Tunachotatua",
      items: [
        {
          title: "Uaminifu kwa chanzo asilia",
          body: "Maneno yanayoonekana kwenye skrini yanatoka katika kitabu, hubiri au kitabu cha nyimbo kilichochapishwa. Hakuna kinachoandikwa upya wakati wa ibada, na MessageFlow haibadilishi, haifupishi wala haitafsiri maandiko.",
        },
        {
          title: "Tayari kwa sekunde chache",
          body: "Tafuta kwa kichwa, rejea, namba ya aya au mstari wa wimbo, kisha uonyeshe kwenye skrini ya pili kwa mkato mmoja wa kibodi, huku ibada ikiendelea.",
        },
        {
          title: "Bure na bila intaneti",
          body: "Bure kwa kila kanisa. Ikishasakinishwa, inafanya kazi yote kwenye kompyuta yako, bila akaunti na bila intaneti baadaye.",
        },
      ],
    },
    features: {
      title: "Kilichomo kwenye maktaba",
      lead: "Sakinisha mara moja, kisha tumia bila intaneti.",
      items: [
        {
          title: "Mahubiri na machapisho",
          body: "Tafuta kwa kichwa, msimbo wa hubiri, mwaka, maneno au namba ya aya, kisha onyesha aya moja.",
        },
        {
          title: "Biblia",
          body: "Andika rejea kama Yohana 3:16, au neno kuu. Songa mstari kwa mstari kwa vitufe vya mishale.",
        },
        {
          title: "Nyimbo",
          body: "Tafuta wimbo kwa kichwa chake au mstari wa maneno yake, kisha uonyeshe ubeti kwa ubeti, pamoja na kiitikio mahali pake.",
        },
      ],
      table: {
        caption: "Maudhui kwa lugha",
        columns: { en: "Kiingereza", fr: "Kifaransa", sw: "Kiswahili" },
        branham: "Mahubiri ya Ndugu Branham",
        frank: "Nyaraka za Ndugu Frank",
        frankNote: "Kiingereza: vitabu na vijitabu 16, barua za mzunguko 76, mikutano 100. Kifaransa: mikutano 700.",
        bible: "Tafsiri ya Biblia",
        songs: "Nyimbo",
        notAvailable: "Haipatikani",
        hymnal: "The Christian Hymnal",
        hymnalNote: "Nyimbo pamoja na ufunguo wake, zinatumiwa kwa ruhusa.",
      },
    },
    install: {
      title: "Kutoka kupakua hadi kuonyesha",
      lead: "Hatua nne. Hakuna akaunti, na hakuna intaneti baada ya kusakinisha.",
      steps: [
        {
          n: "01",
          title: "Pakua",
          body: "Bonyeza Pakua kwa Windows. Faili ni takriban {size} na inafanya kazi kwenye Windows 10 na 11.",
        },
        {
          n: "02",
          title: "Sakinisha",
          body: "Fungua faili uliyopakua na ufuate hatua. Ikiwa Windows inaonyesha onyo la buluu, bonyeza “More info”, kisha “Run anyway”. Inahitaji nafasi ya takriban {space}.",
        },
        {
          n: "03",
          title: "Unganisha projekta",
          body: "Chomeka projekta au TV, bonyeza Win+P, kisha chagua Extend.",
        },
        {
          n: "04",
          title: "Tafuta na uonyeshe",
          body: "Fungua MessageFlow Media, chagua lugha, tafuta unachohitaji, kisha bonyeza Ctrl+P.",
        },
      ],
    },
    cta: {
      title: "Ilete kanisani kwako",
      body: "MessageFlow Media ni bure. Ipakue, isakinishe, na uko tayari kwa ibada ijayo.",
    },
    footer: {
      blurb:
        "Programu ya Windows ya bure kwa timu za media za kanisa: mahubiri, Biblia na nyimbo, bila intaneti.",
      github: "GitHub",
      contact: "Wasiliana nasi",
      sources: "Vyanzo asilia",
      sourceVoiceOfGod: "Voice of God Recordings",
      sourceKrefeld: "Freie Volksmission Krefeld",
      sourceBroadcasts: "Matangazo ya mahubiri ya kila wiki",
      resources: "Rasilimali",
      download: "Pakua",
      license: "Leseni",
      copyright: "© 2026 Josué Kabuya. Haki zote zimehifadhiwa.",
      legal: [
        "MessageFlow Media ni mradi huru, wa bure kwa matumizi ya makanisa. Haiuzwi, na haipaswi kutumika kuchangisha fedha.",
        "Mahubiri, mistari ya Biblia na nyimbo vimewekwa kama vilivyo katika vyanzo vyake asilia. MessageFlow Media haiviandiki upya, haivifupishi wala haivitafsiri.",
        "Mahubiri, Biblia na nyimbo ni mali ya waandishi na wachapishaji wake. Tafadhali heshimu haki za Voice of God Recordings, Freie Volksmission na wamiliki wengine wote wa kazi asilia.",
        "MessageFlow Media haihusiani na Voice of God Recordings wala haijaidhinishwa nayo, isipokuwa ikielezwa wazi kwa maandishi.",
        "Nyaraka za Ndugu Frank zimechapishwa na Freie Volksmission Krefeld; viungo vya tovuti yake na matangazo yake viko hapo juu kama vyanzo asilia. MessageFlow Media haihusiani na Freie Volksmission wala haijaidhinishwa nayo.",
      ],
    },
    feedback: {
      title: "Maoni na msaada",
      pageSubtitle:
        "Tuma maoni, wazo, au tatizo. Tunasoma kila ujumbe.",
      lead: "Programu ya Windows inabaki nje ya mtandao. Tumia fomu hii kuwasiliana na timu ya MessageFlow.",
      calloutTitle: "Una swali au wazo?",
      calloutBody:
        "Tutumie maoni, wazo, au tueleze tatizo. Tunafurahi kukusaidia.",
      calloutCta: "Fungua fomu",
      nameLabel: "Jina",
      nameOptional: "(si lazima)",
      namePlaceholder: "Jina lako",
      emailLabel: "Barua pepe",
      emailPlaceholder: "wewe@mfano.com",
      categoryLabel: "Aina",
      categories: {
        comment: "Maoni",
        feature: "Wazo",
        bug: "Tatizo",
      },
      messageLabel: "Ujumbe",
      messagePlaceholder: "Tunawezaje kusaidia?",
      submit: "Tuma ujumbe",
      submitting: "Inatuma…",
      again: "Tuma ujumbe mwingine",
      success: "Ujumbe wako umetumwa kikamilifu.",
      successDetail:
        "Asante kwa maoni yako. Tutawasiliana nawe ikiwa jibu litahitajika.",
      error: "Kumetokea hitilafu. Tafadhali jaribu tena baadaye kidogo.",
      errorConfig: "Ujumbe hauwezi kutumwa kwa sasa. Tafadhali jaribu tena baadaye.",
      errorValidation: "Tafadhali kagua sehemu zilizoonyeshwa.",
      emailInvalid: "Weka anwani sahihi ya barua pepe.",
      messageRequired: "Weka ujumbe.",
    },
    notify: {
      downloadStarted: "Upakuaji wako umeanza.",
      title: "Ungependa kujulishwa toleo jipya linapotoka?",
      body: "Tutakutumia barua pepe fupi toleo jipya la MessageFlow Media likiwa tayari. Hakuna kingine.",
      accept: "Ndiyo, nijulishe",
      decline: "Hapana, asante",
      emailLabel: "Barua pepe yako",
      emailPlaceholder: "wewe@mfano.com",
      submit: "Nijulishe",
      submitting: "Inatuma…",
      privacy:
        "Tunatumia barua pepe yako tu kutangaza matoleo mapya. Hatuiuzi kamwe, na unaweza kujiondoa wakati wowote.",
      emailInvalid: "Weka anwani sahihi ya barua pepe.",
      error: "Kumetokea hitilafu. Tafadhali jaribu tena baadaye kidogo.",
      successTitle: "Angalia sanduku lako la barua",
      successBody:
        "Tumekutumia barua pepe. Bonyeza kitufe kilichomo ili kuthibitisha. Usipoiona, angalia kwenye barua taka (spam).",
      close: "Funga",
    },
    subscription: {
      confirmTitle: "Thibitisha barua pepe yako",
      confirmBody: "Bonyeza kitufe ili uanze kupokea barua pepe toleo jipya linapotoka.",
      confirmButton: "Thibitisha barua pepe yangu",
      confirming: "Inathibitisha…",
      confirmedTitle: "Umejiandikisha",
      confirmedBody: "Asante. Tutakutumia barua pepe toleo jipya la MessageFlow Media likiwa tayari.",
      expiredTitle: "Kiungo hiki kimeisha muda",
      expiredBody: "Tafadhali jiandikishe tena: bonyeza Pakua kwa Windows kisha chagua “Ndiyo, nijulishe”.",
      invalidTitle: "Kiungo hiki si sahihi",
      invalidBody: "Huenda kimeshatumika. Ikiwa umeshathibitisha, kila kitu kiko sawa.",
      unsubscribeTitle: "Jiondoe",
      unsubscribeBody:
        "Bonyeza kitufe ili uache kupokea barua pepe kuhusu matoleo mapya. Barua pepe yako itafutwa.",
      unsubscribeButton: "Jiondoe",
      unsubscribing: "Inaondoa…",
      unsubscribedTitle: "Umejiondoa",
      unsubscribedBody: "Barua pepe yako imefutwa. Hutapokea barua pepe zaidi kutoka kwetu.",
      unsubscribeInvalidBody: "Kiungo hiki si sahihi. Tafadhali tumia kiungo kutoka kwenye mojawapo ya barua pepe zetu.",
      error: "Kumetokea hitilafu. Tafadhali jaribu tena baadaye kidogo.",
      home: "Rudi ukurasa wa mwanzo",
    },
  },
};

export function interpolate(template: string, values: Record<string, string>) {
  return template.replace(/\{(\w+)\}/g, (_, key: string) => values[key] ?? "");
}

/**
 * Installer size in the reader's units (French writes megabytes as "Mo"), with a
 * non-breaking space so "598" and "MB" never wrap onto separate lines.
 */
export function localizedSize(locale: Locale, size: string) {
  const units =
    locale === "fr"
      ? size.replace(/\bMB\b/, "Mo").replace(/\bGB\b/, "Go").replace(/(\d)\.(\d)/, "$1,$2")
      : size;
  return units.replace(/ /g, " ");
}

/** "2026-10" as "October 2026", "octobre 2026", or "Oktoba 2026". */
export function localizedMonth(locale: Locale, month: string) {
  const [year, monthNumber] = month.split("-").map(Number);
  return new Intl.DateTimeFormat(localeHtmlLang[locale], {
    month: "long",
    year: "numeric",
    timeZone: "UTC",
  }).format(new Date(Date.UTC(year, monthNumber - 1, 1)));
}
