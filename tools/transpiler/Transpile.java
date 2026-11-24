// SPDX-License-Identifier: EPL-1.0
import com.github.javaparser.JavaParser;
import com.github.javaparser.StaticJavaParser;
import com.github.javaparser.ParserConfiguration;
import com.github.javaparser.ast.CompilationUnit;
import com.github.javaparser.ast.ImportDeclaration;
import com.github.javaparser.ast.Modifier;
import com.github.javaparser.ast.Node;
import com.github.javaparser.ast.ArrayCreationLevel;
import com.github.javaparser.ast.NodeList;
import com.github.javaparser.ast.PackageDeclaration;
import com.github.javaparser.ast.body.*;
import com.github.javaparser.ast.expr.*;
import com.github.javaparser.ast.stmt.*;
import com.github.javaparser.ast.type.*;
import com.github.javaparser.printer.DefaultPrettyPrinterVisitor;
import com.github.javaparser.printer.configuration.DefaultPrinterConfiguration;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.*;
import java.util.stream.Collectors;

/**
 * Translates the subset of Java that the extractors of Portfolio Performance use into C#.
 * The output targets a runtime that offers the Java library under its Java names
 * (namespace JavaShim), so most code keeps its shape and only the syntax changes.
 *
 * Usage: java Transpile <outDir> <knownMethodsFile> <file.java>...
 * Every construct the translator cannot express is written as a compile error
 * "#error TRANSPILE: ..." so it never passes unnoticed.
 */
public class Transpile
{
    /** Method references of the form X::new and the number of arguments their target takes. */
    static final Map<String, Integer> CTOR_ARITY = new HashMap<>();
    /** Methods of base classes that are not translated (runtime classes), as "Class.method". */
    static final Set<String> RUNTIME_METHODS = new HashSet<>();
    /** class name -> base class name, over all translated files. */
    static final Map<String, String> SUPER = new HashMap<>();
    /** class name -> methods declared there. */
    static final Map<String, Set<String>> DECLARED = new HashMap<>();
    /** "File.java:method" of the anonymous class in that method -> C# expression of a hand-written class that replaces it. */
    static final Map<String, String> ANONYMOUS = new HashMap<>();
    /** "Class.method" of methods that are left out (they need parts of PP that are not ported). */
    static final Set<String> DROP = new HashSet<>();
    /** Import prefixes that are left out together with the dropped methods. */
    static final List<String> SKIP_IMPORTS = new ArrayList<>();
    /** Class -> C# members added verbatim (e.g. abstract members Java leaves implicit). */
    static final Map<String, List<String>> INJECT = new HashMap<>();
    /** using directives every file gets, for nested types Java code reaches through an implemented interface. */
    static final List<String> USINGS = new ArrayList<>();
    /** Interfaces with one method that Java code implements with lambdas; they get an adapter class XLambda. */
    static final Set<String> FUNCTIONAL = new HashSet<>();
    static final Map<String, String> FUNCTIONAL_RETURNS = new HashMap<>();
    /** Tests (Class.method) that check what PP's online services deliver; they are emitted as skipped. */
    static final Set<String> ONLINE_TESTS = new HashSet<>();
    /**
     * Entries of the settings file the translation used, as "kind key" (e.g. "drop AbstractPDFExtractor.lookupCoin").
     * run.sh compares them with the file after both runs, so an entry that no longer matches PP is reported.
     */
    static final Set<String> USED = new TreeSet<>();

    static int ctorArity(String key, int fallback)
    {
        if (!CTOR_ARITY.containsKey(key)) return fallback;
        USED.add("ctor " + key);
        return CTOR_ARITY.get(key);
    }

    static final Set<String> CS_KEYWORDS = Set.of("base", "string", "object", "params", "in", "out", "ref", "event",
        "operator", "lock", "is", "as", "internal", "namespace", "checked", "decimal", "delegate", "fixed", "implicit",
        "explicit", "extern", "readonly", "sbyte", "sealed", "sizeof", "stackalloc", "struct", "typeof", "uint",
        "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "override", "foreach", "bool",
        "where", "select", "from", "value", "get", "set");

    /** A Java identifier that is a C# keyword gets the @ prefix. Contextual keywords are fine as they are. */
    static String esc(String name)
    {
        return CS_KEYWORDS.contains(name) && !Set.of("where", "select", "from", "value", "get", "set").contains(name) ? "@" + name : name;
    }

    static final Map<String, String> TYPE_MAP = Map.ofEntries(
        Map.entry("String", "string"), Map.entry("Object", "object"),
        Map.entry("Integer", "int?"), Map.entry("Long", "long?"), Map.entry("Double", "double?"),
        Map.entry("Boolean", "bool?"), Map.entry("Character", "char?"), Map.entry("Void", "object"), Map.entry("Entry", "MapEntry"),
        Map.entry("Exception", "Exception"));

    /** Static receivers whose Java class collides with a C# keyword or BCL class. */
    static final Map<String, String> STATIC_RECEIVER = Map.ofEntries(
        Map.entry("String", "JString"),
        Map.entry("Math", "JMath"),
        Map.entry("Integer", "JInteger"),
        Map.entry("Long", "JLong"),
        Map.entry("Double", "JDouble"),
        Map.entry("Character", "JCharacter"),
        Map.entry("Boolean", "JBoolean"),
        Map.entry("Objects", "JObjects"),
        Map.entry("Arrays", "JArrays"),
        Map.entry("Collections", "JCollections"),
        Map.entry("List", "JList"),
        Map.entry("Set", "JSet"),
        Map.entry("Map", "JMap"),
        Map.entry("Optional", "JOptional"));

    public static void main(String[] args) throws IOException
    {
        Path out = Paths.get(args[0]);
        for (String line : Files.readAllLines(Paths.get(args[1])))
        {
            line = line.trim();
            if (line.isEmpty() || line.startsWith("#")) continue;
            if (line.startsWith("ctor "))
            {
                String[] p = line.substring(5).trim().split("\\s+");
                CTOR_ARITY.put(p[0], Integer.parseInt(p[1]));
            }
            else if (line.startsWith("super "))
            {
                String[] p = line.substring(6).trim().split("\\s+");
                SUPER.put(p[0], p[1]);
            }
            else if (line.startsWith("functional "))
                FUNCTIONAL.add(line.substring(11).trim());
            else if (line.startsWith("online "))
                ONLINE_TESTS.add(line.substring(7).trim());
            else if (line.startsWith("returns "))
            {
                String[] p = line.substring(8).trim().split("\\s+", 2);
                FUNCTIONAL_RETURNS.put(p[0], p[1]);
            }
            else if (line.startsWith("using "))
                USINGS.add(line + ";");
            else if (line.startsWith("drop "))
                DROP.add(line.substring(5).trim());
            else if (line.startsWith("skipimport "))
                SKIP_IMPORTS.add(line.substring(11).trim());
            else if (line.startsWith("inject "))
            {
                String[] p = line.substring(7).trim().split("\\s+", 2);
                INJECT.computeIfAbsent(p[0], k -> new ArrayList<>()).add(p[1]);
            }
            else if (line.startsWith("anonymous "))
            {
                String[] p = line.substring(10).trim().split("\\s+", 2);
                ANONYMOUS.put(p[0], p[1]);
            }
            else RUNTIME_METHODS.add(line);
        }

        ParserConfiguration cfg = new ParserConfiguration().setLanguageLevel(ParserConfiguration.LanguageLevel.JAVA_21);
        JavaParser parser = new JavaParser(cfg);
        List<CompilationUnit> units = new ArrayList<>();
        List<Path> paths = new ArrayList<>();
        for (int i = 2; i < args.length; i++)
        {
            Path p = Paths.get(args[i]);
            var result = parser.parse(p);
            if (!result.isSuccessful()) throw new IllegalStateException(p + ": " + result.getProblems());
            CompilationUnit cu = result.getResult().get();
            units.add(cu);
            paths.add(p);
            cu.findAll(ClassOrInterfaceDeclaration.class).forEach(c -> {
                c.getExtendedTypes().stream().findFirst().ifPresent(t -> SUPER.put(c.getNameAsString(), t.getNameAsString()));
                DECLARED.put(c.getNameAsString(), c.getMethods().stream().map(m -> m.getNameAsString()).collect(Collectors.toSet()));
            });
        }

        Files.createDirectories(out);
        int errors = 0;
        for (int i = 0; i < units.size(); i++)
        {
            CompilationUnit cu = units.get(i);
            Rewrite.apply(cu);
            Printer printer = new Printer(paths.get(i).getFileName().toString());
            cu.accept(printer, null);
            String code = printer.toString();
            errors += code.split("#error TRANSPILE", -1).length - 1;
            String name = paths.get(i).getFileName().toString().replace(".java", ".g.cs");
            Files.writeString(out.resolve(name),
                "// <auto-generated> Translated from " + source(paths.get(i)) + " of Portfolio Performance, do not edit.\n" +
                "// Copyright (c) Andreas Buchen and the Portfolio Performance contributors. Eclipse Public License 1.0, see LICENSE and NOTICE.md.\n" +
                "#nullable disable\n#pragma warning disable\n" + code, StandardCharsets.UTF_8);
        }
        System.out.println("translated " + units.size() + " files, " + errors + " untranslatable constructs");
        String usedFile = System.getenv("TRANSPILE_USED");
        if (usedFile != null)
            Files.write(Paths.get(usedFile), USED, StandardCharsets.UTF_8, StandardOpenOption.CREATE, StandardOpenOption.APPEND);
    }

    /** The path of a PP source from its package root on, such as name/abuchen/portfolio/util/Isin.java. */
    static String source(Path p)
    {
        String path = p.toString().replace('\\', '/');
        int i = path.lastIndexOf("name/abuchen/portfolio/");
        return i < 0 ? p.getFileName().toString() : path.substring(i);
    }

    /** True when a base class of className declares the method (so C# needs "override"). */
    static boolean overridesBase(String className, String method)
    {
        String c = SUPER.get(className);
        while (c != null)
        {
            if (DECLARED.getOrDefault(c, Set.of()).contains(method) || RUNTIME_METHODS.contains(c + "." + method)) return true;
            c = SUPER.get(c);
        }
        return false;
    }

    /** AST changes that make the tree expressible in C# before printing. */
    static class Rewrite
    {
        static void apply(CompilationUnit cu)
        {
            for (MethodDeclaration m : cu.findAll(MethodDeclaration.class))
            {
                String owner = m.findAncestor(ClassOrInterfaceDeclaration.class).map(c -> c.getNameAsString()).orElse("");
                if (DROP.contains(owner + "." + m.getNameAsString())) { USED.add("drop " + owner + "." + m.getNameAsString()); m.remove(); }
            }
            cu.getImports().removeIf(i -> SKIP_IMPORTS.stream().filter(prefix -> i.getNameAsString().startsWith(prefix))
                .peek(prefix -> USED.add("skipimport " + prefix)).count() > 0);

            // <T extends G<?>> void m(T x): C# has no wildcards, so the wildcard becomes the type parameter: <T_W> void m(G<T_W> x).
            for (MethodDeclaration m : cu.findAll(MethodDeclaration.class))
                for (TypeParameter tp : m.getTypeParameters())
                {
                    if (tp.getTypeBound().size() != 1) continue;
                    ClassOrInterfaceType bound = tp.getTypeBound().get(0);
                    if (bound.getTypeArguments().isEmpty() || !bound.getTypeArguments().get().stream().allMatch(a -> a instanceof WildcardType w && w.getExtendedType().isEmpty() && w.getSuperType().isEmpty())) continue;
                    String old = tp.getNameAsString(), fresh = old + "_W";
                    ClassOrInterfaceType replacement = bound.clone();
                    replacement.setTypeArguments(new NodeList<>(new ClassOrInterfaceType(null, fresh)));
                    for (ClassOrInterfaceType t : m.findAll(ClassOrInterfaceType.class))
                        if (t.getNameAsString().equals(old) && t.getScope().isEmpty() && t.getTypeArguments().isEmpty() && t != bound)
                            t.replace(replacement.clone());
                    tp.setName(fresh);
                    tp.setTypeBound(new NodeList<>());
                }

            // The enclosing class reads a component of a nested record directly (pair.tax); C# reads it
            // through its accessor. Names that are also fields of a class of the file stay as they are.
            Set<String> components = cu.findAll(RecordDeclaration.class).stream().flatMap(r -> r.getParameters().stream())
                .map(Parameter::getNameAsString).collect(Collectors.toSet());
            Set<String> classFields = cu.findAll(ClassOrInterfaceDeclaration.class).stream().flatMap(c -> c.getFields().stream())
                .flatMap(f -> f.getVariables().stream()).map(VariableDeclarator::getNameAsString).collect(Collectors.toSet());
            for (FieldAccessExpr fa : cu.findAll(FieldAccessExpr.class))
            {
                if (!components.contains(fa.getNameAsString()) || classFields.contains(fa.getNameAsString())) continue;
                if (fa.getScope() instanceof ThisExpr || fa.findAncestor(RecordDeclaration.class).isPresent()) continue;
                if (fa.getParentNode().orElse(null) instanceof AssignExpr ae && ae.getTarget() == fa) continue;
                fa.replace(new MethodCallExpr(fa.getScope().clone(), fa.getNameAsString()));
            }

            // Java unboxes a Long field where a long is needed; C# reads the value of the long? explicitly.
            Set<String> boxed = Set.of("Long", "Integer", "Double");
            Set<String> boxedFields = cu.findAll(FieldDeclaration.class).stream()
                .filter(f -> f.getElementType() instanceof ClassOrInterfaceType t && boxed.contains(t.getNameAsString()))
                .flatMap(f -> f.getVariables().stream()).map(VariableDeclarator::getNameAsString).collect(Collectors.toSet());
            for (FieldAccessExpr fa : cu.findAll(FieldAccessExpr.class))
            {
                if (!boxedFields.contains(fa.getNameAsString()) || !needsPrimitive(cu, fa, boxed)) continue;
                fa.replace(new FieldAccessExpr(fa.clone(), "Value"));
            }

            // A lambda passed where a functional interface is expected becomes new XLambda(lambda).
            for (LambdaExpr le : cu.findAll(LambdaExpr.class))
            {
                Optional<String> target = functionalTarget(cu, le);
                if (target.isPresent())
                {
                    ObjectCreationExpr wrap = new ObjectCreationExpr(null, new ClassOrInterfaceType(null, target.get() + "Lambda"), new NodeList<>());
                    le.replace(wrap);
                    wrap.addArgument(le);
                }
            }

            // An empty List.of() takes its element type from what the method or the lambda returns.
            for (MethodCallExpr mc : cu.findAll(MethodCallExpr.class))
            {
                if (!mc.getNameAsString().equals("of") || !mc.getArguments().isEmpty() || mc.getTypeArguments().isPresent()
                    || !(mc.getScope().orElse(null) instanceof NameExpr scope) || !scope.getNameAsString().equals("List")
                    || !(mc.getParentNode().orElse(null) instanceof ReturnStmt)) continue;
                Node owner = mc.getParentNode().get().getParentNode().orElse(null);
                while (owner != null && !(owner instanceof MethodDeclaration) && !(owner instanceof LambdaExpr))
                    owner = owner.getParentNode().orElse(null);
                Type returned = null;
                if (owner instanceof MethodDeclaration md)
                    returned = md.getType();
                else if (owner instanceof LambdaExpr le && le.getParentNode().orElse(null) instanceof ObjectCreationExpr wrap
                    && wrap.getType().getNameAsString().endsWith("Lambda"))
                {
                    String iface = wrap.getType().getNameAsString().replaceAll("Lambda$", "");
                    if (FUNCTIONAL_RETURNS.containsKey(iface))
                    {
                        USED.add("returns " + iface);
                        returned = StaticJavaParser.parseType(FUNCTIONAL_RETURNS.get(iface));
                    }
                }
                if (returned instanceof ClassOrInterfaceType rt && rt.getTypeArguments().isPresent() && rt.getTypeArguments().get().size() == 1)
                    mc.setTypeArguments(rt.getTypeArguments().get().get(0).clone());
            }

            // Java keeps a local variable and a method of the same name apart, C# does not: such a local gets a suffix.
            for (CallableDeclaration<?> m : cu.findAll(CallableDeclaration.class))
            {
                Set<String> called = m.findAll(MethodCallExpr.class).stream().filter(c -> c.getScope().isEmpty())
                    .map(MethodCallExpr::getNameAsString).collect(Collectors.toSet());
                for (VariableDeclarator v : m.findAll(VariableDeclarator.class))
                {
                    String name = v.getNameAsString();
                    if (!called.contains(name)) continue;
                    for (NameExpr use : m.findAll(NameExpr.class))
                        if (use.getNameAsString().equals(name)) use.setName(name + "_");
                    v.setName(name + "_");
                }
            }

            // Java scopes pattern variables by flow, C# by block: a name used twice in a method gets a suffix.
            for (CallableDeclaration<?> m : cu.findAll(CallableDeclaration.class))
            {
                Map<String, Integer> seen = new HashMap<>();
                for (TypePatternExpr tp : m.findAll(TypePatternExpr.class))
                {
                    String name = tp.getNameAsString();
                    int n = seen.merge(name, 1, Integer::sum);
                    if (n == 1) continue;
                    String fresh = name + "_" + n;
                    Node scope = tp.findAncestor(Statement.class).orElse(null);
                    if (scope == null) continue;
                    for (NameExpr ne : scope.findAll(NameExpr.class)) if (ne.getNameAsString().equals(name)) ne.setName(fresh);
                    tp.setName(fresh);
                }
            }

            // C# does not allow a field and a method of the same name: the field gets a trailing underscore.
            for (ClassOrInterfaceDeclaration c : cu.findAll(ClassOrInterfaceDeclaration.class))
            {
                Set<String> methods = c.getMethods().stream().map(m -> m.getNameAsString()).collect(Collectors.toSet());
                for (FieldDeclaration f : c.getFields())
                    for (VariableDeclarator v : f.getVariables())
                    {
                        String name = v.getNameAsString();
                        if (!methods.contains(name)) continue;
                        v.setName(name + "_");
                        for (FieldAccessExpr fa : cu.findAll(FieldAccessExpr.class))
                            if (fa.getNameAsString().equals(name)) fa.setName(name + "_");
                        for (NameExpr ne : c.findAll(NameExpr.class))
                            if (ne.getNameAsString().equals(name) && !shadowed(ne, name)) ne.setName(name + "_");
                    }
            }

            // X::new and instance method references become lambdas.
            for (MethodReferenceExpr ref : cu.findAll(MethodReferenceExpr.class))
            {
                String id = ref.getIdentifier();
                Expression scope = ref.getScope();
                String scopeText = scope.toString();
                Expression replacement;
                if (id.equals("new"))
                {
                    // orElseThrow(X::new) takes a supplier: the constructor without arguments.
                    boolean supplier = ref.getParentNode().orElse(null) instanceof MethodCallExpr owner && owner.getNameAsString().equals("orElseThrow");
                    int arity = supplier ? 0 : ctorArity(scopeText, 1);
                    replacement = lambda(arity, ps -> new ObjectCreationExpr(null, new ClassOrInterfaceType(null, scopeText), args(ps)));
                }
                else if (scope instanceof ClassExpr ce && id.equals("isInstance"))
                {
                    replacement = new LambdaExpr(new NodeList<>(new Parameter(new UnknownType(), "x")),
                        new ExpressionStmt(new InstanceOfExpr(new NameExpr("x"), (ReferenceType) ce.getType())), true);
                }
                else if (scope instanceof ThisExpr || scopeText.matches("[a-z][A-Za-z0-9_]*"))
                {
                    // bound method reference: this::m or obj::m, arity from the call site
                    int arity = boundArity(ref);
                    replacement = lambda(arity, ps -> new MethodCallExpr(scope.clone(), id, args(ps)));
                }
                else
                {
                    // Type::method: static method with one argument, or instance method on the argument
                    String key = scopeText + "::" + id;
                    int arity = ctorArity(key, -1);
                    if (arity == 0)
                        replacement = lambda(1, ps -> new MethodCallExpr(new NameExpr(ps.get(0)), id));
                    else if (arity > 0)
                        replacement = lambda(arity, ps -> new MethodCallExpr(new NameExpr(scopeText), id, args(ps)));
                    else
                        // Type::method without an entry: an instance method on the argument (getters, predicates).
                        replacement = lambda(1, ps -> new MethodCallExpr(new NameExpr(ps.get(0)), id));
                }
                ref.replace(replacement);
            }

            // Diamond: take the type arguments from the declared type.
            for (ObjectCreationExpr oc : cu.findAll(ObjectCreationExpr.class))
            {
                if (oc.getType().getTypeArguments().map(NodeList::isEmpty).orElse(false) && inferFromConstructor(cu, oc)) continue;
                if (oc.getType().getTypeArguments().map(NodeList::isEmpty).orElse(false))
                {
                    Optional<Type> target = declaredType(oc);
                    if (target.isEmpty())
                        target = computeIfAbsentValue(oc);
                    if (target.isPresent() && target.get() instanceof ClassOrInterfaceType ct && ct.getTypeArguments().isPresent())
                        oc.getType().setTypeArguments(ct.getTypeArguments().get().stream().map(Type::clone).collect(Collectors.toCollection(NodeList::new)));
                    else if (oc.getType().getNameAsString().equals("Pair") && oc.getArguments().size() == 2)
                        // Without a declared type C# infers the type arguments from a generic method.
                        oc.replace(new MethodCallExpr(new NameExpr("Pair"), "of", oc.getArguments()));
                    else
                    {
                        // var x = new Inner<>(...) inside a generic class: Inner takes the same type parameters.
                        Optional<ClassOrInterfaceDeclaration> outer = oc.findAncestor(ClassOrInterfaceDeclaration.class);
                        if (outer.isPresent() && !outer.get().getTypeParameters().isEmpty())
                            oc.getType().setTypeArguments(outer.get().getTypeParameters().stream()
                                .map(tp -> (Type) new ClassOrInterfaceType(null, tp.getNameAsString())).collect(Collectors.toCollection(NodeList::new)));
                    }
                }
            }
        }

        /**
         * new C<>(args) for a class C of this file: binds C's type parameters from the declared types of the
         * arguments and from the target type through C's base class; what stays open becomes Object.
         */
        static boolean inferFromConstructor(CompilationUnit cu, ObjectCreationExpr oc)
        {
            String name = oc.getType().getNameAsString();
            Optional<ClassOrInterfaceDeclaration> cls = cu.findAll(ClassOrInterfaceDeclaration.class).stream().filter(c -> c.getNameAsString().equals(name)).findFirst();
            if (cls.isEmpty() || cls.get().getTypeParameters().isEmpty()) return false;
            List<String> tps = cls.get().getTypeParameters().stream().map(TypeParameter::getNameAsString).collect(Collectors.toList());
            Map<String, Type> binding = new HashMap<>();
            for (ConstructorDeclaration ctor : cls.get().getConstructors())
            {
                if (ctor.getParameters().size() != oc.getArguments().size()) continue;
                for (int i = 0; i < oc.getArguments().size(); i++)
                {
                    Optional<Type> argType = declaredTypeOf(oc.getArguments().get(i));
                    if (argType.isPresent()) unify(ctor.getParameter(i).getType(), argType.get(), tps, binding);
                }
            }
            Optional<Type> target = declaredType(oc);
            if (target.isPresent() && !cls.get().getExtendedTypes().isEmpty())
            {
                // The target is a supertype further up (Matcher<T> for TypeSafeDiagnosingMatcher<T>): match by position.
                ClassOrInterfaceType base = cls.get().getExtendedTypes().get(0);
                if (target.get() instanceof ClassOrInterfaceType tt && base.getTypeArguments().isPresent() && tt.getTypeArguments().isPresent()
                    && base.getTypeArguments().get().size() == tt.getTypeArguments().get().size())
                    for (int i = 0; i < tt.getTypeArguments().get().size(); i++)
                        unify(base.getTypeArguments().get().get(i), tt.getTypeArguments().get().get(i), tps, binding);
            }
            if (target.isPresent() && target.get() instanceof ClassOrInterfaceType tt && tt.getNameAsString().equals(name))
                unify(new ClassOrInterfaceType(null, new SimpleName(name), new NodeList<>(tps.stream().map(t -> (Type) new ClassOrInterfaceType(null, t)).collect(Collectors.toList()))), tt, tps, binding);
            // Unbound parameters inside a generic class with the same parameter names keep those names.
            Set<String> outer = oc.findAncestor(ClassOrInterfaceDeclaration.class).map(c -> c.getTypeParameters().stream().map(TypeParameter::getNameAsString).collect(Collectors.toSet())).orElse(Set.of());
            oc.getType().setTypeArguments(tps.stream().map(t -> binding.containsKey(t) ? binding.get(t).clone()
                    : outer.contains(t) ? (Type) new ClassOrInterfaceType(null, t) : (Type) new ClassOrInterfaceType(null, "Object"))
                .collect(Collectors.toCollection(NodeList::new)));
            return true;
        }

        static void unify(Type pattern, Type actual, List<String> tps, Map<String, Type> binding)
        {
            if (pattern instanceof ClassOrInterfaceType pc && pc.getScope().isEmpty() && pc.getTypeArguments().isEmpty() && tps.contains(pc.getNameAsString()))
            {
                if (!(actual instanceof WildcardType)) binding.putIfAbsent(pc.getNameAsString(), actual);
                return;
            }
            if (pattern instanceof ArrayType pa && actual instanceof ArrayType aa) { unify(pa.getComponentType(), aa.getComponentType(), tps, binding); return; }
            if (pattern instanceof ClassOrInterfaceType pc && actual instanceof ClassOrInterfaceType ac
                && pc.getNameAsString().equals(ac.getNameAsString()) && pc.getTypeArguments().isPresent() && ac.getTypeArguments().isPresent()
                && pc.getTypeArguments().get().size() == ac.getTypeArguments().get().size())
                for (int i = 0; i < pc.getTypeArguments().get().size(); i++)
                    unify(pc.getTypeArguments().get().get(i), ac.getTypeArguments().get().get(i), tps, binding);
        }

        /** The declared type of a name: a parameter or a local variable of the enclosing method. */
        static Optional<Type> declaredTypeOf(Expression e)
        {
            if (e instanceof ThisExpr)
                return e.findAncestor(ClassOrInterfaceDeclaration.class).map(c -> (Type) new ClassOrInterfaceType(null, new SimpleName(c.getNameAsString()),
                    c.getTypeParameters().isEmpty() ? null : c.getTypeParameters().stream().map(tp -> (Type) new ClassOrInterfaceType(null, tp.getNameAsString())).collect(Collectors.toCollection(NodeList::new))));
            if (!(e instanceof NameExpr ne)) return Optional.empty();
            String name = ne.getNameAsString();
            Optional<CallableDeclaration> m = e.findAncestor(CallableDeclaration.class);
            if (m.isEmpty()) return Optional.empty();
            for (Object o : m.get().getParameters())
            {
                Parameter p = (Parameter) o;
                if (p.getNameAsString().equals(name)) return Optional.of(p.isVarArgs() ? new ArrayType(p.getType().clone()) : p.getType());
            }
            for (VariableDeclarator v : m.get().findAll(VariableDeclarator.class))
                if (v.getNameAsString().equals(name) && !v.getType().isVarType()) return Optional.of(v.getType());
            return Optional.empty();
        }

        /** True when a parameter or local variable of the enclosing method or lambda has this name. */
        static boolean shadowed(Node n, String name)
        {
            Node cur = n;
            while (cur != null && !(cur instanceof ClassOrInterfaceDeclaration))
            {
                if (cur instanceof MethodDeclaration md && md.getParameters().stream().anyMatch(p -> p.getNameAsString().equals(name))) return true;
                if (cur instanceof ConstructorDeclaration cd && cd.getParameters().stream().anyMatch(p -> p.getNameAsString().equals(name))) return true;
                if (cur instanceof LambdaExpr le && le.getParameters().stream().anyMatch(p -> p.getNameAsString().equals(name))) return true;
                if (cur instanceof BlockStmt bs && bs.findAll(VariableDeclarator.class).stream().anyMatch(v -> v.getNameAsString().equals(name)
                        && v.findAncestor(BlockStmt.class).orElse(null) == bs)) return true;
                cur = cur.getParentNode().orElse(null);
            }
            return false;
        }

        /** The functional interface a lambda argument goes to, from the declarations of the same file. */
        static Optional<String> functionalTarget(CompilationUnit cu, LambdaExpr le)
        {
            Node parent = le.getParentNode().orElse(null);
            String callee = null;
            NodeList<Expression> args = null;
            if (parent instanceof ExplicitConstructorInvocationStmt eci)
            {
                callee = eci.findAncestor(ClassOrInterfaceDeclaration.class).map(c -> c.getNameAsString()).orElse(null);
                args = eci.getArguments();
            }
            else if (parent instanceof ObjectCreationExpr oc) { callee = oc.getType().getNameAsString(); args = oc.getArguments(); }
            else if (parent instanceof MethodCallExpr mc && mc.getArguments().contains(le)) { callee = mc.getNameAsString(); args = mc.getArguments(); }
            else if (parent instanceof ReturnStmt)
            {
                // return (x) -> ... in a method that returns a functional interface.
                Node owner = parent.getParentNode().orElse(null);
                while (owner != null && !(owner instanceof MethodDeclaration) && !(owner instanceof LambdaExpr))
                    owner = owner.getParentNode().orElse(null);
                if (owner instanceof MethodDeclaration md && md.getType() instanceof ClassOrInterfaceType rt
                    && FUNCTIONAL.contains(rt.getNameAsString()))
                    return Optional.of(rt.getNameAsString());
                return Optional.empty();
            }
            if (callee == null || args == null) return Optional.empty();
            int index = args.indexOf(le);
            int arity = args.size();
            String name = callee;
            for (CallableDeclaration<?> d : cu.findAll(CallableDeclaration.class))
            {
                if (!d.getNameAsString().equals(name) || d.getParameters().size() != arity) continue;
                Type t = d.getParameter(index).getType();
                if (t instanceof ClassOrInterfaceType ct && FUNCTIONAL.contains(ct.getNameAsString())) return Optional.of(ct.getNameAsString());
            }
            return Optional.empty();
        }

        static int boundArity(MethodReferenceExpr ref)
        {
            String key = "bound::" + ref.getIdentifier();
            return ctorArity(key, 1);
        }

        static NodeList<Expression> args(List<String> ps)
        {
            return ps.stream().map(NameExpr::new).collect(Collectors.toCollection(NodeList::new));
        }

        static LambdaExpr lambda(int arity, java.util.function.Function<List<String>, Expression> body)
        {
            List<String> ps = new ArrayList<>();
            for (int i = 0; i < arity; i++) ps.add("p" + i);
            NodeList<Parameter> params = ps.stream().map(p -> new Parameter(new UnknownType(), p)).collect(Collectors.toCollection(NodeList::new));
            return new LambdaExpr(params, new ExpressionStmt(body.apply(ps)), true);
        }

        /**
         * True where Java unboxes the expression: the value of a compound assignment, the value assigned to a
         * primitive variable, or the argument of a method whose parameter is not itself boxed.
         */
        static boolean needsPrimitive(CompilationUnit cu, Expression e, Set<String> boxed)
        {
            Node parent = e.getParentNode().orElse(null);
            // Through a minus sign, brackets and the branches of a ?: to where the value goes.
            while (parent instanceof UnaryExpr || parent instanceof EnclosedExpr
                || parent instanceof ConditionalExpr ce && ce.getCondition() != e)
            {
                e = (Expression) parent;
                parent = e.getParentNode().orElse(null);
            }
            if (parent instanceof AssignExpr ae && ae.getValue() == e)
            {
                if (ae.getOperator() != AssignExpr.Operator.ASSIGN) return true;
                Optional<Type> target = declaredTypeOf(ae.getTarget());
                return target.isPresent() && target.get().isPrimitiveType();
            }
            if (parent instanceof VariableDeclarator vd) return vd.getType().isPrimitiveType();
            if (parent instanceof MethodCallExpr mc && mc.getArguments().contains(e))
            {
                int index = mc.getArguments().indexOf(e);
                for (MethodDeclaration d : cu.findAll(MethodDeclaration.class))
                    if (d.getNameAsString().equals(mc.getNameAsString()) && d.getParameters().size() == mc.getArguments().size())
                        return !(d.getParameter(index).getType() instanceof ClassOrInterfaceType t && boxed.contains(t.getNameAsString()));
                return true;
            }
            return false;
        }

        /** new X<>() as the value a lambda gives map.computeIfAbsent(key, k -> new X<>()): the value type of the map. */
        static Optional<Type> computeIfAbsentValue(ObjectCreationExpr oc)
        {
            Node body = oc.getParentNode().orElse(null);
            Node lambda = body instanceof ExpressionStmt ? body.getParentNode().orElse(null) : body;
            if (!(lambda instanceof LambdaExpr) || !(lambda.getParentNode().orElse(null) instanceof MethodCallExpr mc)
                || !mc.getNameAsString().equals("computeIfAbsent") || mc.getScope().isEmpty())
                return Optional.empty();
            Optional<Type> map = declaredTypeOf(mc.getScope().get());
            if (map.isPresent() && map.get() instanceof ClassOrInterfaceType mt && mt.getTypeArguments().isPresent()
                && mt.getTypeArguments().get().size() == 2)
                return Optional.of(mt.getTypeArguments().get().get(1));
            return Optional.empty();
        }

        static Optional<Type> declaredType(ObjectCreationExpr oc)
        {
            Node parent = oc.getParentNode().orElse(null);
            if (parent instanceof VariableDeclarator vd && !vd.getType().isVarType()) return Optional.of(vd.getType());
            if (parent instanceof AssignExpr ae)
            {
                String target = ae.getTarget().toString().replace("this.", "");
                Optional<ClassOrInterfaceDeclaration> cls = oc.findAncestor(ClassOrInterfaceDeclaration.class);
                if (cls.isPresent())
                    for (FieldDeclaration f : cls.get().getFields())
                        for (VariableDeclarator v : f.getVariables())
                            if (esc(v.getNameAsString()).equals(target)) return Optional.of(v.getType());
            }
            if (parent instanceof ReturnStmt)
            {
                Optional<MethodDeclaration> m = oc.findAncestor(MethodDeclaration.class);
                if (m.isPresent() && oc.findAncestor(LambdaExpr.class).isEmpty()) return Optional.of(m.get().getType());
            }
            return Optional.empty();
        }
    }

    static class Printer extends DefaultPrettyPrinterVisitor
    {
        String currentClass = null;
        final Deque<String> classes = new ArrayDeque<>();

        final String fileName;

        Printer(String fileName)
        {
            super(new DefaultPrinterConfiguration());
            this.fileName = fileName;
        }

        void fail(String what)
        {
            printer.println();
            printer.println("#error TRANSPILE: " + what.replace('\n', ' '));
        }

        // ---------- compilation unit ----------

        @Override
        public void visit(CompilationUnit n, Void arg)
        {
            // Not "using System": System.Type would clash with the nested Type enums of the model.
            printer.println("using Exception = System.Exception;");
            printer.println("using JavaShim;");
            Set<String> usings = new LinkedHashSet<>();
            for (ImportDeclaration imp : n.getImports())
            {
                String name = imp.getNameAsString();
                if (name.startsWith("java.") || name.startsWith("javax.") || name.startsWith("com.google.") || name.startsWith("org."))
                {
                    if (imp.isStatic()) usings.add("using static JavaShim." + lastTwo(name, imp.isAsterisk()) + ";");
                    continue;
                }
                if (imp.isStatic())
                    usings.add("using static " + (imp.isAsterisk() ? name : name.substring(0, name.lastIndexOf('.'))) + ";");
                else if (imp.isAsterisk())
                    usings.add("using " + name + ";");
                else
                {
                    String owner = name.substring(0, name.lastIndexOf('.'));
                    String ownerLast = owner.substring(owner.lastIndexOf('.') + 1);
                    if (Character.isUpperCase(ownerLast.charAt(0))) usings.add("using static " + owner + ";");
                    else usings.add("using " + owner + ";");
                }
            }
            usings.addAll(USINGS);
            usings.forEach(printer::println);
            printer.println();
            String ns = n.getPackageDeclaration().map(PackageDeclaration::getNameAsString).orElse("Global");
            printer.println("namespace " + ns);
            printer.println("{");
            printer.indent();
            for (TypeDeclaration<?> t : n.getTypes())
            {
                t.accept(this, arg);
                printer.println();
            }
            printer.unindent();
            printer.println("}");
        }

        static String lastTwo(String name, boolean asterisk)
        {
            // java.util.Objects.requireNonNull -> Objects (static import of a member)
            String[] p = name.split("\\.");
            return asterisk ? "J" + p[p.length - 1] : "J" + p[p.length - 2];
        }

        // ---------- declarations ----------

        String access(NodeList<Modifier> mods)
        {
            // Java lets outer and nested classes use each other's private members; C# does not.
            if (mods.contains(Modifier.privateModifier())) return "internal ";
            return "public ";
        }

        boolean has(NodeList<Modifier> mods, Modifier.Keyword k)
        {
            return mods.stream().anyMatch(m -> m.getKeyword() == k);
        }

        @Override
        public void visit(ClassOrInterfaceDeclaration n, Void arg)
        {
            printComment(n.getComment(), arg);
            classes.push(n.getNameAsString());
            StringBuilder head = new StringBuilder(access(n.getModifiers()));
            if (has(n.getModifiers(), Modifier.Keyword.ABSTRACT)) head.append("abstract ");
            if (has(n.getModifiers(), Modifier.Keyword.FINAL) && !n.isInterface()) head.append("sealed ");
            head.append(n.isInterface() ? "interface " : "partial class ").append(n.getNameAsString());
            printer.print(head.toString());
            printTypeParams(n.getTypeParameters());
            List<String> bases = new ArrayList<>();
            n.getExtendedTypes().forEach(t -> bases.add(typeText(t)));
            n.getImplementedTypes().forEach(t -> bases.add(typeText(t)));
            if (!bases.isEmpty()) printer.print(" : " + String.join(", ", bases));
            printWhere(n.getTypeParameters());
            printer.println();
            printer.println("{");
            printer.indent();
            for (String member : INJECT.getOrDefault(n.getNameAsString(), List.of())) printer.println(member);
            for (BodyDeclaration<?> m : n.getMembers())
            {
                m.accept(this, arg);
                printer.println();
            }
            printer.unindent();
            printer.println("}");
            classes.pop();
            if (n.isInterface() && FUNCTIONAL.contains(n.getNameAsString()) && n.getMethods().size() == 1)
            {
                MethodDeclaration m = n.getMethods().get(0);
                String ret = typeText(m.getType());
                List<String> ptypes = m.getParameters().stream().map(p -> typeText(p.getType())).collect(Collectors.toList());
                String fn = ret.equals("void")
                    ? (ptypes.isEmpty() ? "System.Action" : "System.Action<" + String.join(", ", ptypes) + ">")
                    : "System.Func<" + String.join(", ", ptypes) + (ptypes.isEmpty() ? "" : ", ") + ret + ">";
                String params = m.getParameters().stream().map(p -> typeText(p.getType()) + " " + esc(p.getNameAsString())).collect(Collectors.joining(", "));
                String argsText = m.getParameters().stream().map(p -> esc(p.getNameAsString())).collect(Collectors.joining(", "));
                printer.println("public sealed class " + n.getNameAsString() + "Lambda : " + n.getNameAsString());
                printer.println("{");
                printer.println("    private readonly " + fn + " f;");
                printer.println("    public " + n.getNameAsString() + "Lambda(" + fn + " f) { this.f = f; }");
                printer.println("    public " + ret + " " + m.getNameAsString() + "(" + params + ") " + (ret.equals("void") ? "{ f(" + argsText + "); }" : "=> f(" + argsText + ");"));
                printer.println("}");
            }
        }

        @Override
        public void visit(RecordDeclaration n, Void arg)
        {
            String name = n.getNameAsString();
            classes.push(name);
            printer.print(access(n.getModifiers()) + "sealed partial class " + name);
            printTypeParams(n.getTypeParameters());
            List<String> bases = n.getImplementedTypes().stream().map(this::typeText).collect(Collectors.toList());
            if (!bases.isEmpty()) printer.print(" : " + String.join(", ", bases));
            printer.println();
            printer.println("{");
            printer.indent();
            List<String> ps = new ArrayList<>();
            for (Parameter p : n.getParameters())
            {
                String t = typeText(p.getType());
                printer.println("private readonly " + t + " _" + esc(p.getNameAsString()) + ";");
                printer.println("public " + t + " " + esc(p.getNameAsString()) + "() => _" + esc(p.getNameAsString()) + ";");
                ps.add(t + " " + esc(p.getNameAsString()));
            }
            printer.println("public " + name + "(" + String.join(", ", ps) + ")");
            printer.println("{");
            for (Parameter p : n.getParameters()) printer.println("    _" + esc(p.getNameAsString()) + " = " + esc(p.getNameAsString()) + ";");
            printer.println("}");
            String fields = n.getParameters().stream().map(p -> "_" + esc(p.getNameAsString())).collect(Collectors.joining(", "));
            printer.println("public override bool Equals(object o) => o is " + name + " other && " +
                n.getParameters().stream().map(p -> "Equals(_" + esc(p.getNameAsString()) + ", other._" + esc(p.getNameAsString()) + ")").collect(Collectors.joining(" && ")) + ";");
            printer.println("public override int GetHashCode() => System.HashCode.Combine(" + fields + ");");
            for (BodyDeclaration<?> m : n.getMembers()) { m.accept(this, arg); printer.println(); }
            printer.unindent();
            printer.println("}");
            classes.pop();
        }

        @Override
        public void visit(EnumDeclaration n, Void arg)
        {
            if (n.getMembers().isEmpty() && n.getEntries().stream().allMatch(e -> e.getArguments().isEmpty() && e.getClassBody().isEmpty()))
            {
                printer.println(access(n.getModifiers()) + "enum " + n.getNameAsString());
                printer.println("{");
                printer.println("    " + n.getEntries().stream().map(e -> e.getNameAsString()).collect(Collectors.joining(", ")));
                printer.println("}");
            }
            else fail("enum with members " + n.getNameAsString());
        }

        void printTypeParams(NodeList<TypeParameter> tps)
        {
            if (tps.isEmpty()) return;
            printer.print("<" + tps.stream().map(TypeParameter::getNameAsString).collect(Collectors.joining(", ")) + ">");
        }

        void printWhere(NodeList<TypeParameter> tps)
        {
            for (TypeParameter tp : tps)
                if (!tp.getTypeBound().isEmpty())
                    printer.print(" where " + tp.getNameAsString() + " : " + tp.getTypeBound().stream().map(this::typeText).collect(Collectors.joining(", ")));
        }

        @Override
        public void visit(FieldDeclaration n, Void arg)
        {
            printComment(n.getComment(), arg);
            boolean inInterface = n.getParentNode().filter(p -> p instanceof ClassOrInterfaceDeclaration c && c.isInterface()).isPresent();
            StringBuilder sb = new StringBuilder(inInterface ? "public " : access(n.getModifiers()));
            if (has(n.getModifiers(), Modifier.Keyword.STATIC) || inInterface) sb.append("static ");
            printer.print(sb.toString());
            printer.print(typeText(n.getVariables().get(0).getType()) + " ");
            for (int i = 0; i < n.getVariables().size(); i++)
            {
                VariableDeclarator v = n.getVariables().get(i);
                if (i > 0) printer.print(", ");
                printer.print(esc(v.getNameAsString()));
                if (v.getInitializer().isPresent())
                {
                    printer.print(" = ");
                    v.getInitializer().get().accept(this, arg);
                }
            }
            printer.print(";");
        }

        @Override
        public void visit(MethodDeclaration n, Void arg)
        {
            printComment(n.getComment(), arg);
            String cls = classes.peek();
            if (n.getAnnotations().stream().anyMatch(an -> an.getNameAsString().equals("Test")))
            {
                boolean online = ONLINE_TESTS.contains(cls + "." + n.getNameAsString());
                if (online) USED.add("online " + cls + "." + n.getNameAsString());
                printer.println(online
                    ? "[Xunit.Fact(Skip = \"checks what PP's online coin lookup delivers, which the translation does not have\")]"
                    : "[Xunit.Fact]");
            }
            boolean inInterface = n.getParentNode().filter(p -> p instanceof ClassOrInterfaceDeclaration c && c.isInterface()).isPresent();
            String name = n.getNameAsString();
            StringBuilder sb = new StringBuilder();
            boolean isStatic = has(n.getModifiers(), Modifier.Keyword.STATIC);
            String ret = typeText(n.getType());

            // java.lang.Object methods map to their C# counterparts.
            if (!isStatic && name.equals("equals") && n.getParameters().size() == 1) { name = "Equals"; ret = "bool"; sb.append("public override "); }
            else if (!isStatic && name.equals("hashCode") && n.getParameters().isEmpty()) { name = "GetHashCode"; sb.append("public override "); }
            else if (!isStatic && name.equals("toString") && n.getParameters().isEmpty()) { name = "ToString"; sb.append("public override "); }
            else if (inInterface)
            {
                if (isStatic) sb.append("public static ");
            }
            else
            {
                sb.append(access(n.getModifiers()));
                if (isStatic) sb.append("static ");
                else if (has(n.getModifiers(), Modifier.Keyword.ABSTRACT)) sb.append(overridesBase(cls, name) ? "abstract override " : "abstract ");
                else if (overridesBase(cls, name)) sb.append("override ");
                else if (!has(n.getModifiers(), Modifier.Keyword.PRIVATE) && !has(n.getModifiers(), Modifier.Keyword.FINAL)) sb.append("virtual ");
            }
            printer.print(sb + ret + " " + name);
            printTypeParams(n.getTypeParameters());
            printParams(n.getParameters(), arg);
            printWhere(n.getTypeParameters());
            if (n.getBody().isPresent())
            {
                printer.println();
                n.getBody().get().accept(this, arg);
            }
            else printer.print(";");
        }

        void printParams(NodeList<Parameter> ps, Void arg)
        {
            printer.print("(");
            for (int i = 0; i < ps.size(); i++)
            {
                if (i > 0) printer.print(", ");
                Parameter p = ps.get(i);
                if (p.isVarArgs()) printer.print("params " + typeText(p.getType()) + "[] " + esc(p.getNameAsString()));
                else printer.print(typeText(p.getType()) + " " + esc(p.getNameAsString()));
            }
            printer.print(")");
        }

        @Override
        public void visit(ConstructorDeclaration n, Void arg)
        {
            printComment(n.getComment(), arg);
            printer.print(access(n.getModifiers()) + n.getNameAsString());
            printParams(n.getParameters(), arg);
            NodeList<Statement> stmts = n.getBody().getStatements();
            int skip = 0;
            if (!stmts.isEmpty() && stmts.get(0) instanceof ExplicitConstructorInvocationStmt eci)
            {
                printer.print(eci.isThis() ? " : this" : " : base");
                printArguments(eci.getArguments(), arg);
                skip = 1;
            }
            printer.println();
            printer.println("{");
            printer.indent();
            for (int i = skip; i < stmts.size(); i++) { stmts.get(i).accept(this, arg); printer.println(); }
            printer.unindent();
            printer.print("}");
        }

        @Override
        public void visit(InitializerDeclaration n, Void arg)
        {
            if (n.isStatic())
            {
                printer.println("static " + classes.peek() + "()");
                n.getBody().accept(this, arg);
            }
            else fail("instance initializer");
        }

        @Override
        public void visit(AnnotationDeclaration n, Void arg) { fail("annotation declaration"); }

        // Annotations carry nothing C# needs, except the test markers.
        @Override
        public void visit(MarkerAnnotationExpr n, Void arg)
        {
            if (n.getNameAsString().equals("Test")) printer.print("[Xunit.Fact]");
        }

        @Override
        public void visit(NormalAnnotationExpr n, Void arg) { }

        @Override
        public void visit(SingleMemberAnnotationExpr n, Void arg) { }

        @Override
        protected void printMemberAnnotations(NodeList<AnnotationExpr> annotations, Void arg)
        {
            for (AnnotationExpr a : annotations)
                if (a.getNameAsString().equals("Test")) printer.println("[Xunit.Fact]");
        }

        @Override
        protected void printAnnotations(NodeList<AnnotationExpr> annotations, boolean prefixWithASpace, Void arg) { }

        // ---------- types ----------

        String typeText(Type t)
        {
            if (t instanceof PrimitiveType pt)
                return switch (pt.getType()) { case BOOLEAN -> "bool"; case BYTE -> "sbyte"; default -> pt.asString(); };
            if (t instanceof ArrayType at) return typeText(at.getComponentType()) + "[]";
            if (t instanceof VarType) return "var";
            if (t instanceof VoidType) return "void";
            if (t instanceof WildcardType wt)
                return wt.getExtendedType().map(this::typeText).orElse("object");
            if (t instanceof ClassOrInterfaceType ct)
            {
                String name = ct.getNameAsString();
                if (ct.getScope().isPresent())
                {
                    String scope = ct.getScope().get().getNameAsString();
                    if (scope.equals("Map") && name.equals("Entry")) name = "MapEntry";
                    else if (!Character.isLowerCase(scope.charAt(0))) name = typeText(ct.getScope().get()) + "." + name;
                    else name = ct.getScope().get().asString() + "." + name;
                }
                if (name.equals("Entry")) name = "MapEntry";
                if (name.equals("Class") && ct.getTypeArguments().map(ta -> ta.stream().allMatch(a -> a instanceof WildcardType)).orElse(true)) return "Class";
                // Any other unbounded wildcard (Transaction<?> field or parameter): resolved at run time.
                if (ct.getTypeArguments().map(ta -> !ta.isEmpty() && ta.stream().allMatch(a -> a instanceof WildcardType w && w.getExtendedType().isEmpty() && w.getSuperType().isEmpty())).orElse(false)) return "dynamic";
                if (TYPE_MAP.containsKey(name) && ct.getTypeArguments().isEmpty()) return TYPE_MAP.get(name);
                StringBuilder sb = new StringBuilder(name);
                ct.getTypeArguments().ifPresent(ta -> sb.append("<").append(ta.stream().map(a -> typeText(a).replace("?", "")).collect(Collectors.joining(", "))).append(">"));
                return sb.toString();
            }
            if (t instanceof UnknownType) return "";
            return t.asString();
        }

        @Override
        public void visit(ClassOrInterfaceType n, Void arg) { printer.print(typeText(n)); }

        @Override
        public void visit(PrimitiveType n, Void arg) { printer.print(typeText(n)); }

        @Override
        public void visit(ArrayType n, Void arg) { printer.print(typeText(n)); }

        // ---------- statements ----------

        @Override
        public void visit(ForEachStmt n, Void arg)
        {
            printer.print("foreach (" + typeText(n.getVariable().getVariables().get(0).getType()) + " " + esc(n.getVariable().getVariables().get(0).getNameAsString()) + " in ");
            n.getIterable().accept(this, arg);
            printer.print(") ");
            n.getBody().accept(this, arg);
        }

        @Override
        public void visit(VariableDeclarationExpr n, Void arg)
        {
            printer.print(typeText(n.getVariables().get(0).getType()) + " ");
            for (int i = 0; i < n.getVariables().size(); i++)
            {
                VariableDeclarator v = n.getVariables().get(i);
                if (i > 0) printer.print(", ");
                printer.print(esc(v.getNameAsString()));
                if (v.getInitializer().isPresent()) { printer.print(" = "); v.getInitializer().get().accept(this, arg); }
            }
        }

        @Override
        public void visit(TryStmt n, Void arg)
        {
            if (!n.getResources().isEmpty())
            {
                printer.print("using (");
                n.getResources().get(0).accept(this, arg);
                printer.print(") ");
                if (n.getResources().size() > 1) fail("try with several resources");
                if (n.getCatchClauses().isEmpty() && n.getFinallyBlock().isEmpty()) { n.getTryBlock().accept(this, arg); return; }
                printer.println("{");
                printer.indent();
                NodeList<Expression> none = new NodeList<>();
                TryStmt inner = new TryStmt(n.getTryBlock(), n.getCatchClauses(), n.getFinallyBlock().orElse(null));
                inner.setParentNode(n.getParentNode().orElse(null));
                visit(inner, arg);
                printer.unindent();
                printer.println("}");
                return;
            }
            super.visit(n, arg);
        }

        @Override
        public void visit(CatchClause n, Void arg)
        {
            printer.print(" catch (");
            Parameter p = n.getParameter();
            if (p.getType() instanceof UnionType ut)
            {
                printer.print("Exception " + esc(p.getNameAsString()) + ") when (" +
                    ut.getElements().stream().map(e -> esc(p.getNameAsString()) + " is " + typeText(e)).collect(Collectors.joining(" || ")) + ") ");
            }
            else printer.print(typeText(p.getType()) + " " + esc(p.getNameAsString()) + ") ");
            n.getBody().accept(this, arg);
        }

        @Override
        public void visit(SwitchStmt n, Void arg)
        {
            printer.print("switch (");
            n.getSelector().accept(this, arg);
            printer.println(")");
            printer.println("{");
            printer.indent();
            for (SwitchEntry e : n.getEntries())
            {
                if (e.getLabels().isEmpty()) printer.println("default:");
                else for (Expression l : e.getLabels()) { printer.print("case "); l.accept(this, arg); printer.println(":"); }
                printer.indent();
                for (Statement s : e.getStatements()) { s.accept(this, arg); printer.println(); }
                if (e.getType() != SwitchEntry.Type.STATEMENT_GROUP) printer.println("break;");
                printer.unindent();
            }
            printer.unindent();
            printer.println("}");
        }

        @Override
        public void visit(SwitchExpr n, Void arg)
        {
            printer.print("(");
            n.getSelector().accept(this, arg);
            printer.println(") switch {");
            printer.indent();
            for (SwitchEntry e : n.getEntries())
            {
                if (e.getType() != SwitchEntry.Type.EXPRESSION) { fail("switch expression with block"); continue; }
                if (e.getLabels().isEmpty()) printer.print("_");
                else printer.print(e.getLabels().stream().map(Node::toString).collect(Collectors.joining(" or ")));
                printer.print(" => ");
                ((ExpressionStmt) e.getStatements().get(0)).getExpression().accept(this, arg);
                printer.println(",");
            }
            printer.unindent();
            printer.print("}");
        }

        @Override
        public void visit(SimpleName n, Void arg) { printer.print(esc(n.getIdentifier())); }

        @Override
        public void visit(LocalClassDeclarationStmt n, Void arg) { fail("local class"); }

        @Override
        public void visit(LabeledStmt n, Void arg) { fail("label"); }

        @Override
        public void visit(AssertStmt n, Void arg) { printer.print("System.Diagnostics.Debug.Assert(" + n.getCheck() + ");"); }

        @Override
        public void visit(SynchronizedStmt n, Void arg) { printer.print("lock ("); n.getExpression().accept(this, arg); printer.print(") "); n.getBody().accept(this, arg); }

        // ---------- expressions ----------

        @Override
        public void visit(LambdaExpr n, Void arg)
        {
            NodeList<Parameter> ps = n.getParameters();
            boolean typed = ps.stream().anyMatch(p -> !(p.getType() instanceof UnknownType) && !p.getType().isVarType());
            printer.print("(" + ps.stream().map(p -> (typed ? typeText(p.getType()) + " " : "") + esc(p.getNameAsString())).collect(Collectors.joining(", ")) + ") => ");
            if (n.getBody() instanceof ExpressionStmt es) es.getExpression().accept(this, arg);
            else n.getBody().accept(this, arg);
        }

        @Override
        public void visit(InstanceOfExpr n, Void arg)
        {
            n.getExpression().accept(this, arg);
            printer.print(" is " + typeText(n.getType()).replace("?", ""));
            n.getPattern().ifPresent(p -> {
                if (p instanceof TypePatternExpr tp) printer.print(" " + tp.getNameAsString());
                else fail("record pattern");
            });
        }

        @Override
        public void visit(SuperExpr n, Void arg) { printer.print("base"); }

        @Override
        public void visit(ClassExpr n, Void arg) { printer.print("new Class<" + typeText(n.getType()) + ">()"); }

        @Override
        public void visit(FieldAccessExpr n, Void arg)
        {
            if (n.getNameAsString().equals("length") && !(n.getScope() instanceof ThisExpr))
            {
                n.getScope().accept(this, arg);
                printer.print(".Length");
                return;
            }
            super.visit(n, arg);
        }

        @Override
        public void visit(MethodCallExpr n, Void arg)
        {
            if (n.getScope().isPresent() && n.getScope().get() instanceof NameExpr ne && STATIC_RECEIVER.containsKey(ne.getNameAsString()))
            {
                printer.print(STATIC_RECEIVER.get(ne.getNameAsString()) + "." + n.getNameAsString());
                if (n.getTypeArguments().isPresent())
                    printer.print("<" + n.getTypeArguments().get().stream().map(this::typeText).collect(Collectors.joining(", ")) + ">");
                else if (n.getArguments().isEmpty())
                    targetTypeArguments(n).ifPresent(ta -> printer.print("<" + ta + ">"));
                printArguments(n.getArguments(), arg);
                return;
            }
            if (n.getScope().isPresent() && n.getNameAsString().equals("valueOf") && n.getScope().get().toString().endsWith("Type") && n.getArguments().size() == 1)
            {
                // Java enum valueOf on the C# enums of the model.
                printer.print("System.Enum.Parse<" + n.getScope().get() + ">(");
                n.getArguments().get(0).accept(this, arg);
                printer.print(")");
                return;
            }
            if (n.getScope().isPresent())
            {
                n.getScope().get().accept(this, arg);
                printer.print(".");
            }
            else if (Set.of("getClass", "hashCode", "toString", "equals").contains(n.getNameAsString()))
                printer.print("this."); // java.lang.Object methods are extension methods here, which need a receiver
            printer.print(esc(n.getNameAsString()));
            n.getTypeArguments().ifPresent(ta -> printer.print("<" + ta.stream().map(this::typeText).collect(Collectors.joining(", ")) + ">"));
            printArguments(n.getArguments(), arg);
        }

        /** Type arguments Java infers from the target of a generic factory call without arguments. */
        Optional<String> targetTypeArguments(Expression call)
        {
            Node parent = call.getParentNode().orElse(null);
            Node child = call;
            while (parent instanceof ConditionalExpr || parent instanceof EnclosedExpr) { child = parent; parent = parent.getParentNode().orElse(null); }
            Type target = null;
            if (parent instanceof MethodCallExpr mc && mc.getArguments().contains(child))
            {
                int index = mc.getArguments().indexOf(child);
                for (MethodDeclaration d : call.findCompilationUnit().get().findAll(MethodDeclaration.class))
                    if (d.getNameAsString().equals(mc.getNameAsString()) && d.getParameters().size() == mc.getArguments().size())
                        target = d.getParameter(index).getType();
            }
            if (parent instanceof VariableDeclarator vd && !vd.getType().isVarType()) target = vd.getType();
            else if (parent instanceof ReturnStmt && (call.findAncestor(LambdaExpr.class).isEmpty()
                    || call.findAncestor(MethodDeclaration.class).map(md -> md.isAncestorOf(call.findAncestor(LambdaExpr.class).get()) ? false : true).orElse(false)))
                target = call.findAncestor(MethodDeclaration.class).map(MethodDeclaration::getType).orElse(null);
            else if (parent instanceof AssignExpr ae)
            {
                String name = ae.getTarget().toString().replace("this.", "");
                var cls = call.findAncestor(ClassOrInterfaceDeclaration.class);
                if (cls.isPresent())
                    for (FieldDeclaration f : cls.get().getFields())
                        for (VariableDeclarator v : f.getVariables())
                            if (v.getNameAsString().equals(name)) target = v.getType();
            }
            if (target instanceof ClassOrInterfaceType ct && ct.getTypeArguments().isPresent())
                return Optional.of(ct.getTypeArguments().get().stream().map(this::typeText).collect(Collectors.joining(", ")));
            return Optional.empty();
        }

        @Override
        public void visit(ObjectCreationExpr n, Void arg)
        {
            if (n.getAnonymousClassBody().isPresent())
            {
                // Keyed by the enclosing method, not the line, so a change elsewhere in the file does not move it.
                String method = n.findAncestor(MethodDeclaration.class).map(m -> m.getNameAsString()).orElse("");
                String key = fileName + ":" + method;
                if (ANONYMOUS.containsKey(key))
                {
                    if (!USED.add("anonymous " + key)) { fail("second anonymous class in " + key + ", which known.txt replaces by one class"); return; }
                    printer.print(ANONYMOUS.get(key));
                    return;
                }
                // An anonymous subclass that only overrides dropped methods (the online lookups) is the class itself.
                boolean onlyDropped = n.getAnonymousClassBody().get().stream().allMatch(b -> b instanceof MethodDeclaration md
                    && DROP.stream().anyMatch(d -> d.endsWith("." + md.getNameAsString())));
                if (!onlyDropped) { fail("anonymous class " + n.getType() + " at " + key); return; }
                n.setAnonymousClassBody(null);
                visit(n, arg);
                return;
            }
            printer.print("new " + typeText(n.getType()));
            printArguments(n.getArguments(), arg);
        }

        @Override
        public void visit(ArrayCreationExpr n, Void arg)
        {
            printer.print("new " + typeText(n.getElementType()));
            for (ArrayCreationLevel l : n.getLevels())
            {
                printer.print("[");
                l.getDimension().ifPresent(d -> d.accept(this, arg));
                printer.print("]");
            }
            n.getInitializer().ifPresent(i -> { printer.print(" "); i.accept(this, arg); });
        }

        @Override
        public void visit(CastExpr n, Void arg)
        {
            // A lambda cast to a functional interface becomes new XLambda(lambda), as where it is passed.
            Expression inner = n.getExpression();
            while (inner.isEnclosedExpr())
                inner = inner.asEnclosedExpr().getInner();
            if (inner.isLambdaExpr())
            {
                printer.print("new " + typeText(n.getType()) + "Lambda(");
                inner.accept(this, arg);
                printer.print(")");
                return;
            }
            // Java casts a value of a type parameter to a class; C# only through object. A cast to a class
            // never runs a conversion, so going through object changes nothing else.
            if (n.getType() instanceof ClassOrInterfaceType ct && !TYPE_MAP.containsKey(ct.getNameAsString()))
            {
                printer.print("((" + typeText(n.getType()) + ") (object) ");
                n.getExpression().accept(this, arg);
                printer.print(")");
                return;
            }
            printer.print("((" + typeText(n.getType()) + ") ");
            n.getExpression().accept(this, arg);
            printer.print(")");
        }

        @Override
        public void visit(TextBlockLiteralExpr n, Void arg)
        {
            printer.print("@\"" + n.asString().replace("\"", "\"\"") + "\"");
        }

        @Override
        public void visit(CharLiteralExpr n, Void arg) { printer.print("'" + n.getValue() + "'"); }

        @Override
        public void visit(LongLiteralExpr n, Void arg) { printer.print(n.getValue()); }

        @Override
        public void visit(DoubleLiteralExpr n, Void arg)
        {
            String v = n.getValue();
            if (v.endsWith("d") || v.endsWith("D")) v = v.substring(0, v.length() - 1);
            printer.print(v);
        }

        @Override
        public void visit(BinaryExpr n, Void arg)
        {
            if (n.getOperator() == BinaryExpr.Operator.UNSIGNED_RIGHT_SHIFT) { fail(">>>"); return; }
            super.visit(n, arg);
        }
    }
}
